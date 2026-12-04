using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Lapin.Relay;

/// <summary>
/// The relay of shared sessions (docs/plan-multiplayer.md). A host's engine
/// opens <c>/relay/host?room=&lt;room&gt;</c>; each guest opens
/// <c>/relay/join?room=&lt;room&gt;</c>. The relay moves binary frames between
/// them and reads none: they are encrypted end to end with the invitation's
/// secret, which never reaches it.
/// <code>
///   host → relay   [3][guest u32][payload]   to that guest
///                  [4][guest u32]            close that guest
///   relay → host   [1][guest u32]            a guest came
///                  [2][guest u32]            a guest left
///                  [3][guest u32][payload]   from that guest
///   guest ↔ relay  [payload]                 as it is
/// </code>
/// The app maps it after <c>UseWebSockets</c>.
/// </summary>
public static class RelayEndpoints
{
    const int MaxMessage = 256 << 20;

    static bool ValidRoom(string? room) => room is { Length: >= 8 and <= 32 } && room.All(char.IsAsciiLetterOrDigit);

    /// <summary>The relay's endpoints under <c>/relay</c>; the rooms open now, for a health check or a test.</summary>
    public static RelayRooms MapRelay(this IEndpointRouteBuilder app, RelayOptions options)
    {
        var rooms = new RelayRooms();

        app.MapGet("/relay/health", (RequestDelegate)(ctx =>
        {
            ctx.Response.ContentType = "application/json; charset=utf-8";
            return ctx.Response.WriteAsync($$"""{"ok":true,"rooms":{{rooms.Count}}}""");
        }));

        app.Map("/relay/host", async ctx =>
        {
            var id = ctx.Request.Query["room"].ToString();
            if (!ctx.WebSockets.IsWebSocketRequest || !ValidRoom(id)) { ctx.Response.StatusCode = 400; return; }
            if (options.HostAllowed is { } allowed && !allowed(ctx, id)) { ctx.Response.StatusCode = 403; return; }
            if (rooms.Count >= options.MaxRooms) { ctx.Response.StatusCode = 503; return; }
            // The room is there before the host's connection is: the host may hand out its invitation the moment it is accepted.
            var room = new Room();
            if (!rooms.All.TryAdd(id, room)) { ctx.Response.StatusCode = 409; return; }
            try
            {
                var ws = await ctx.WebSockets.AcceptWebSocketAsync();
                room.Open(ws);
                await foreach (var frame in Receive(ws, ctx.RequestAborted))
                {
                    if (frame.Length < 5) continue;
                    var guest = BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(1));
                    if (!room.Guests.TryGetValue(guest, out var g)) continue;
                    if (frame[0] == 3) await g.Send(frame.AsMemory(5));
                    else if (frame[0] == 4) await g.Close();
                }
            }
            finally
            {
                rooms.All.TryRemove(new(id, room));
                room.End();
                foreach (var g in room.Guests.Values) await g.Close();
            }
        });

        app.Map("/relay/join", async ctx =>
        {
            var id = ctx.Request.Query["room"].ToString();
            if (!ctx.WebSockets.IsWebSocketRequest || !ValidRoom(id)) { ctx.Response.StatusCode = 400; return; }
            if (!rooms.All.TryGetValue(id, out var room)) { ctx.Response.StatusCode = 404; return; }
            if (room.Guests.Count >= options.MaxGuests) { ctx.Response.StatusCode = 503; return; }
            Peer host;
            try { host = await room.Host.WaitAsync(TimeSpan.FromSeconds(10)); }
            catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) { ctx.Response.StatusCode = 404; return; }
            var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            var guest = new Peer(ws);
            var gid = room.Join(guest);
            try
            {
                await host.Send(Header(1, gid));
                await foreach (var frame in Receive(ws, ctx.RequestAborted))
                {
                    var message = new byte[frame.Length + 5];
                    Header(3, gid).CopyTo(message, 0);
                    frame.CopyTo(message, 5);
                    await host.Send(message);
                }
            }
            finally
            {
                room.Guests.TryRemove(gid, out _);
                try { await host.Send(Header(2, gid)); } catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException) { }
            }
        });

        return rooms;
    }

    static byte[] Header(byte type, uint guest)
    {
        var h = new byte[5];
        h[0] = type;
        BinaryPrimitives.WriteUInt32BigEndian(h.AsSpan(1), guest);
        return h;
    }

    /// <summary>Whole binary messages, until the socket closes or one is too big.</summary>
    static async IAsyncEnumerable<byte[]> Receive(WebSocket ws, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var buffer = new byte[1 << 16];
        while (ws.State == WebSocketState.Open)
        {
            using var ms = new MemoryStream();
            WebSocketReceiveResult r;
            try
            {
                do
                {
                    r = await ws.ReceiveAsync(buffer, ct);
                    if (r.MessageType == WebSocketMessageType.Close) yield break;
                    ms.Write(buffer, 0, r.Count);
                    if (ms.Length > MaxMessage) yield break;
                } while (!r.EndOfMessage);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { yield break; }
            yield return ms.ToArray();
        }
    }
}

/// <summary>The relay's limits, and who may open a room.</summary>
public sealed class RelayOptions
{
    public int MaxRooms { get; init; } = 500;
    public int MaxGuests { get; init; } = 16;
    /// <summary>Whether this request may open the room named (null: anyone, as on the server); the desktop's own relay lets only itself.</summary>
    public Func<HttpContext, string, bool>? HostAllowed { get; init; }
}

/// <summary>The rooms open now.</summary>
public sealed class RelayRooms
{
    internal ConcurrentDictionary<string, Room> All { get; } = new();
    public int Count => All.Count;
}

/// <summary>
/// A socket and the turn to send on it. A peer that does not take a frame in time is cut off, so one stalled guest
/// never holds up the room (the host's loop forwards to each guest in turn).
/// </summary>
sealed class Peer(WebSocket ws)
{
    static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);
    static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(5);
    readonly SemaphoreSlim _sending = new(1, 1);

    public async Task Send(ReadOnlyMemory<byte> frame)
    {
        using var cts = new CancellationTokenSource(SendTimeout);
        try
        {
            await _sending.WaitAsync(cts.Token);
            try { if (ws.State == WebSocketState.Open) await ws.SendAsync(frame, WebSocketMessageType.Binary, true, cts.Token); }
            finally { _sending.Release(); }
        }
        catch (OperationCanceledException) { ws.Abort(); }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException) { }
    }

    /// <summary>Our side of the close sent, without waiting for the peer's answer (which a stalled peer never sends); cut off if even that does not go.</summary>
    public async Task Close()
    {
        using var cts = new CancellationTokenSource(CloseTimeout);
        try
        {
            await _sending.WaitAsync(cts.Token);
            try { if (ws.State is WebSocketState.Open or WebSocketState.CloseReceived) await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cts.Token); }
            finally { _sending.Release(); }
        }
        catch (OperationCanceledException) { ws.Abort(); }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException) { }
    }
}

/// <summary>One shared session: its host (once its connection is accepted) and its guests by number.</summary>
sealed class Room
{
    uint _next;
    readonly TaskCompletionSource<Peer> _host = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<Peer> Host => _host.Task;
    public void Open(WebSocket ws) => _host.TrySetResult(new Peer(ws));
    /// <summary>The host gone (or never accepted): a guest waiting for it is turned away.</summary>
    public void End() => _host.TrySetCanceled();
    public ConcurrentDictionary<uint, Peer> Guests { get; } = new();

    public uint Join(Peer guest)
    {
        var id = Interlocked.Increment(ref _next);
        Guests[id] = guest;
        return id;
    }
}
