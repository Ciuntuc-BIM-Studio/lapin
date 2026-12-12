using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Lapin.Platform;
using Lapin.Relay;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Lapin.Host;

/// <summary>
/// Sharing on this local network (docs/plan-multiplayer.md, LAN direct; decision 1115): the relay's own rooms
/// (<see cref="RelayEndpoints"/>) served by this engine, on this computer's private addresses and a port, only while the
/// project is shared: without a session the app opens no port. The protocol is the relay's, frame for frame, so the
/// invitation, the end-to-end encryption, the roles, each one's undo and the guests' list of what they may call are the
/// same; only the address differs (<c>ws://&lt;address&gt;:&lt;port&gt;/relay</c>). Plain ws is enough: every frame is
/// already sealed with AES-256-GCM under the invitation's key, which never crosses the network.
/// <para>
/// Only this engine may open the room (from 127.0.0.1), and only the room of its invitation: someone on the network
/// can join with the invitation, never host.
/// </para>
/// </summary>
public sealed class LanRelay : IAsyncDisposable
{
    /// <summary>The port tried first (L A N + 30: easy to remember, clear of the engine's 14912…).</summary>
    public const int DefaultPort = 47830;
    /// <summary>How many ports from the one asked are tried when it is taken.</summary>
    public const int Tries = 20;

    readonly WebApplication _app;

    LanRelay(WebApplication app, int port, IReadOnlyList<LanAddress> addresses)
    {
        _app = app;
        Port = port;
        Addresses = addresses;
    }

    public int Port { get; }
    /// <summary>The addresses guests reach it at (this computer's private IPv4 addresses, as listened on).</summary>
    public IReadOnlyList<LanAddress> Addresses { get; }
    /// <summary>The address this engine itself connects to as the room's host.</summary>
    public string HostUrl => $"ws://127.0.0.1:{Port}/relay";

    /// <summary>One address of this computer on a network: the address and the network's name (Wi-Fi, Ethernet…).</summary>
    public sealed record LanAddress(string Address, string Interface);

    /// <summary>
    /// This computer's private IPv4 addresses (RFC 1918, and 169.254 link-local) on the interfaces that are up, not
    /// loopback, not tunnels: where someone on the same network reaches it. The usual ones (192.168…, then 10…, then
    /// 172.16–31…) first.
    /// </summary>
    public static IReadOnlyList<LanAddress> PrivateAddresses()
    {
        var found = new List<LanAddress>();
        NetworkInterface[] all;
        try { all = NetworkInterface.GetAllNetworkInterfaces(); }
        catch (NetworkInformationException) { return found; }
        foreach (var nic in all)
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            IPInterfaceProperties props;
            try { props = nic.GetIPProperties(); }
            catch (NetworkInformationException) { continue; }
            foreach (var u in props.UnicastAddresses)
                if (u.Address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(u.Address) && !IPAddress.IsLoopback(u.Address)
                    && found.All(f => f.Address != u.Address.ToString()))
                    found.Add(new LanAddress(u.Address.ToString(), nic.Name));
        }
        return [.. found.OrderBy(a => Rank(IPAddress.Parse(a.Address))).ThenBy(a => a.Address, StringComparer.Ordinal)];
    }

    static int Rank(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return b[0] == 192 ? 0 : b[0] == 10 ? 1 : b[0] == 172 ? 2 : 3;
    }

    /// <summary>Whether an address is one of a local network's: private IPv4, link-local, loopback, or IPv6's unique-local and link-local.</summary>
    public static bool IsPrivate(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
        if (IPAddress.IsLoopback(a)) return true;
        if (a.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = a.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
        }
        if (a.AddressFamily == AddressFamily.InterNetworkV6)
            return a.IsIPv6LinkLocal || a.IsIPv6UniqueLocal;
        return false;
    }

    /// <summary>
    /// The relay started for the room <paramref name="room"/>, on 127.0.0.1 and <paramref name="addresses"/>, on the first
    /// port from <paramref name="port"/> that is free on all of them (<see cref="Tries"/> ports); none free: an error that says so.
    /// </summary>
    public static async Task<LanRelay> Start(string room, int port, IReadOnlyList<LanAddress>? addresses = null)
    {
        addresses ??= PrivateAddresses();
        if (port is < 1 or > 65535) port = DefaultPort;
        for (var p = port; p < port + Tries && p <= 65535; p++)
        {
            var app = Build(room, p, addresses);
            try
            {
                await app.StartAsync();
                return new LanRelay(app, p, addresses);
            }
            catch (Exception ex) when (EnginePort.InUse(ex) || ex is IOException)
            {
                await app.DisposeAsync();
            }
        }
        throw new CommandException($"Ports {port}–{Math.Min(65535, port + Tries - 1)} are all taken on this computer: choose another port to share on.");
    }

    static WebApplication Build(string room, int port, IReadOnlyList<LanAddress> addresses)
    {
        var builder = WebApplication.CreateSlimBuilder(HostWeb.Options());
        builder.Logging.SetMinimumLevel(LogLevel.Critical);
        builder.WebHost.UseKestrel(o =>
        {
            o.Listen(IPAddress.Loopback, port);
            foreach (var a in addresses) o.Listen(IPAddress.Parse(a.Address), port);
        });
        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
        app.MapRelay(new RelayOptions
        {
            MaxRooms = 1,
            MaxGuests = 16,
            // This engine opens its room from this computer; nobody on the network hosts here.
            HostAllowed = (ctx, id) => id == room && ctx.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip),
        });
        return app;
    }

    public async ValueTask DisposeAsync()
    {
        try { await _app.StopAsync(TimeSpan.FromSeconds(3)); }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { }
        await _app.DisposeAsync();
    }
}

/// <summary>
/// A desktop guest's way to a host on the local network: its window may only talk to this computer (the app's content
/// security policy, and WebKit's mixed content), so its engine opens the connection to the host and passes the frames
/// as they are, still sealed end to end (the window holds the key, not this engine). Only to a relay's join on a
/// private address, and only for the app's own windows.
/// </summary>
public static class LanProxy
{
    /// <summary>The address a guest's window asked to reach, when it is a relay's join on a local network; else why not.</summary>
    public static async Task<(Uri? Target, string? Refused)> Check(string? to)
    {
        if (!Uri.TryCreate(to, UriKind.Absolute, out var u) || u.Scheme != "ws") return (null, "Not a local network address (ws://…).");
        if (!u.AbsolutePath.EndsWith("/join", StringComparison.Ordinal)) return (null, "Not a shared session's address.");
        IPAddress[] ips;
        if (IPAddress.TryParse(u.Host.Trim('[', ']'), out var ip)) ips = [ip];
        else
        {
            try { ips = await Dns.GetHostAddressesAsync(u.DnsSafeHost); }
            catch (SocketException) { return (null, $"{u.Host} is not found on this network."); }
        }
        if (ips.Length == 0 || !ips.All(LanRelay.IsPrivate)) return (null, $"{u.Host} is not on a local network: join through a relay instead.");
        // Connect to the address checked, not to the name again: a second lookup could answer otherwise.
        return (new UriBuilder(u) { Host = ips[0].ToString() }.Uri, null);
    }

    /// <summary>The frames between the window's socket and the host's, each way, until either closes.</summary>
    public static async Task Pipe(System.Net.WebSockets.WebSocket window, Uri target, CancellationToken ct)
    {
        using var host = new System.Net.WebSockets.ClientWebSocket();
        host.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        using var connect = CancellationTokenSource.CreateLinkedTokenSource(ct);
        connect.CancelAfter(TimeSpan.FromSeconds(8));
        try { await host.ConnectAsync(target, connect.Token); }
        catch (Exception ex) when (ex is System.Net.WebSockets.WebSocketException or OperationCanceledException or HttpRequestException)
        {
            await CloseQuietly(window, System.Net.WebSockets.WebSocketCloseStatus.EndpointUnavailable, "unreachable");
            return;
        }
        using var both = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var a = Copy(window, host, both.Token);
        var b = Copy(host, window, both.Token);
        await Task.WhenAny(a, b);
        both.Cancel();
        await CloseQuietly(host, System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, null);
        await CloseQuietly(window, System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, null);
    }

    static async Task Copy(System.Net.WebSockets.WebSocket from, System.Net.WebSockets.WebSocket to, CancellationToken ct)
    {
        var buffer = new byte[1 << 16];
        try
        {
            while (from.State == System.Net.WebSockets.WebSocketState.Open && to.State == System.Net.WebSockets.WebSocketState.Open)
            {
                var r = await from.ReceiveAsync(buffer, ct);
                if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) return;
                await to.SendAsync(buffer.AsMemory(0, r.Count), r.MessageType, r.EndOfMessage, ct);
            }
        }
        catch (Exception ex) when (ex is System.Net.WebSockets.WebSocketException or OperationCanceledException or ObjectDisposedException) { }
    }

    static async Task CloseQuietly(System.Net.WebSockets.WebSocket ws, System.Net.WebSockets.WebSocketCloseStatus status, string? why)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            if (ws.State is System.Net.WebSockets.WebSocketState.Open or System.Net.WebSockets.WebSocketState.CloseReceived)
                await ws.CloseOutputAsync(status, why, cts.Token);
        }
        catch (Exception ex) when (ex is System.Net.WebSockets.WebSocketException or OperationCanceledException or ObjectDisposedException) { }
    }
}
