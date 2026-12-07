using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Layout helpers for hosted devices (forum topic 329, S6, decision 1536), plain geometry, one undo step each: devices along a
/// wall's face (a count spread evenly, or a spacing from a start), and lights in a room (rows × columns, each in the middle of
/// its cell of the room's box, those that fall outside the room left out), under the room's ceiling. What a device is comes as
/// for <c>mep.placeDevice</c>: a type, a kind or a role.
/// </summary>
public static class DeviceLayouts
{
    static JsonObject What(JsonObject a)
    {
        var o = new JsonObject();
        foreach (var k in new[] { "typeId", "kind", "role", "mount", "mountFrom", "mountAt", "recess", "systemId" })
            if (a[k] != null) o[k] = a[k]!.DeepClone();
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        // {wallId, face?: left | right (default left), count? | spacing? (m), from? (m along, default spacing / 2), to? (m), …what} → {ids}.
        r.Command("devicesAlongWall", "Devices along a wall", (ctx, a) =>
        {
            var m = ctx.Model;
            var wall = m.Get((string?)a["wallId"] ?? "") is { Class: IfcClass.Wall } w ? w : throw new CommandException("Pick a wall.");
            var length = PathCurve.Of(wall).Length;
            var face = (string?)a["face"] is "right" ? "right" : "left";
            var stations = new List<double>();
            if (Json.Number(a["spacing"]) is { } spacing)
            {
                if (spacing < 0.1) throw new CommandException("Devices are at least 100 mm apart.");
                var from = Json.Number(a["from"]) ?? spacing / 2;
                var to = Math.Min(Json.Number(a["to"]) ?? length, length);
                for (var s = from; s <= to + 1e-9 && stations.Count < 500; s += spacing) stations.Add(s);
            }
            else
            {
                var n = (int)(Json.Number(a["count"]) ?? 1);
                if (n < 1 || n > 500) throw new CommandException("Place between 1 and 500 devices.");
                for (var i = 0; i < n; i++) stations.Add(length * (i + 0.5) / n);
            }
            var ids = new JsonArray();
            foreach (var s in stations)
            {
                var f = Openings.FrameOf(m, wall, s);
                var at = f.Start + f.Dir * s + f.Left * (face == "left" ? f.YMax : f.YMin);
                var args = What(a);
                args["host"] = wall.Id; args["face"] = face; args["x"] = at.X; args["y"] = at.Y;
                ids.Add((JsonNode)(string)MepModule.PlaceDevice(ctx, args)["id"]!);
            }
            return new JsonObject { ["ids"] = ids };
        });
        // {roomId | storeyId + x, y (a point in the room), rows, columns, …what} → {ids}: lights under the room's ceiling.
        r.Command("lightsInRoom", "Lights in a room", (ctx, a) =>
        {
            var m = ctx.Model;
            Entity? room = (string?)a["roomId"] is { } rid ? m.Get(rid) : null;
            if (room == null && a["x"] != null && Args.Point(a, "x", "y") is var p)
                room = m.OfClass(Rooms.Class).FirstOrDefault(x => ((string?)a["storeyId"] == null || Spatial.StoreyOf(m, x.Id)?.Id == (string?)a["storeyId"]) && Rooms.Stored(x)?.Holds(p) == true);
            if (room is not { Class: Rooms.Class } || Rooms.Stored(room) is not { } outline) throw new CommandException("Pick a room.");
            var rows = (int)(Json.Number(a["rows"]) ?? 1);
            var cols = (int)(Json.Number(a["columns"]) ?? 1);
            if (rows < 1 || cols < 1 || rows * cols > 400) throw new CommandException("Rows and columns between 1 and 400 lights.");
            var pts = outline.Outer;
            var (x0, y0, x1, y1) = (pts.Min(q => q.X), pts.Min(q => q.Y), pts.Max(q => q.X), pts.Max(q => q.Y));
            var ids = new JsonArray();
            var storeyId = Spatial.StoreyOf(m, room.Id)?.Id;
            for (var i = 0; i < rows; i++)
                for (var j = 0; j < cols; j++)
                {
                    var at = new Vec2(x0 + (x1 - x0) * (j + 0.5) / cols, y0 + (y1 - y0) * (i + 0.5) / rows);
                    if (!outline.Holds(at)) continue;
                    var args = What(a);
                    if (args["typeId"] == null && args["kind"] == null && args["role"] == null) args["role"] = "light";
                    args["storeyId"] = storeyId; args["x"] = at.X; args["y"] = at.Y; args["host"] = (string?)a["host"] ?? "ceiling";
                    if ((string?)args["host"] == "ceiling" && HostedDevices.CeilingOver(m, storeyId, at) == null) args["host"] = "none";
                    ids.Add((JsonNode)(string)MepModule.PlaceDevice(ctx, args)["id"]!);
                }
            return new JsonObject { ["ids"] = ids };
        });
    }
}
