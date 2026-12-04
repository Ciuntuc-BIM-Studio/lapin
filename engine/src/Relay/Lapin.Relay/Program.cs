using Lapin.Relay;

// The relay of shared sessions (docs/plan-multiplayer.md), as it runs on a server: Lapin's own, or anyone's
// (Preferences → Sharing → Your own relay). The rooms and pairing are Lapin.RelayCore's (RelayEndpoints), the same the
// desktop host maps when it shares on its local network.
//
//   Lapin.Relay [--urls http://127.0.0.1:3464]   (LAPIN_RELAY_MAX_ROOMS, LAPIN_RELAY_MAX_GUESTS)

var builder = WebApplication.CreateSlimBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
var app = builder.Build();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });
app.MapRelay(new RelayOptions
{
    MaxRooms = int.TryParse(Environment.GetEnvironmentVariable("LAPIN_RELAY_MAX_ROOMS"), out var mr) ? mr : 500,
    MaxGuests = int.TryParse(Environment.GetEnvironmentVariable("LAPIN_RELAY_MAX_GUESTS"), out var mg) ? mg : 16,
});
app.Run();
