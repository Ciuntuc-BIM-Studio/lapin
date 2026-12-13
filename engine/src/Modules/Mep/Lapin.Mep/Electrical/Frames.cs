using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Frames first (forum topic 451, docs/plan-mep.md E1, decisions 3255–3257): an electrician's plan shows the mounting boxes (flush
/// boxes, back boxes, mounting frames) and the conduits between them; what sits in each box is a second drawing or a list. A box
/// is a node of role <see cref="Role"/> (IfcJunctionBox POWER) with a number of modules; the devices in it (sockets, switches,
/// lights…) are its parts (<c>IfcRelAggregates</c>, the box the whole), in its system, and take its place: their point, rotation
/// and height are written from the box after every command that changes it (<see cref="FrameFollowers"/>), each in a slot along
/// the box by its order and the modules it takes. A device placed on its own is what it always was and may be fitted later.
/// </summary>
public static class Frames
{
    public const string Role = "frame", ModulesKey = "modules";
    /// <summary>A box's modules when neither it nor its type says (an Italian 503 box; indicative).</summary>
    public const int DefaultModules = 3;
    /// <summary>How far a device's front stands proud of its box's front.</summary>
    const double Proud = 0.005;

    public static bool IsFrame(Entity e) => Nodes.IsNode(e) && e.Str("role") == Role;

    /// <summary>The box a device is in, or null.</summary>
    public static Entity? FrameOf(IModelView m, string id) => m.RelatingOf(id, IfcClass.RelAggregates) is { } w && IsFrame(w) ? w : null;
    public static bool IsNested(IModelView m, Entity e) => !IsFrame(e) && FrameOf(m, e.Id) != null;

    /// <summary>The devices in a box, in their order (the order they were fitted in).</summary>
    public static List<Entity> DevicesIn(IModelView m, Entity frame) => [.. m.RelatedOf(frame.Id, IfcClass.RelAggregates).Where(Nodes.IsNode)];

    /// <summary>A box's modules: its own, else its type's, else <see cref="DefaultModules"/>.</summary>
    public static int Modules(IModelView m, Entity frame) =>
        (int)Math.Max(1, frame.NumOrNull(ModulesKey) ?? Json.Number(DeviceTypes.SpecOf(m, frame)?[ModulesKey]) ?? DefaultModules);

    /// <summary>The modules a device takes in its box: its own, else its type's, else one per gang.</summary>
    public static int ModulesOf(IModelView m, Entity device) =>
        (int)Math.Max(1, device.NumOrNull(ModulesKey) ?? Json.Number(DeviceTypes.SpecOf(m, device)?[ModulesKey]) ?? DeviceTypes.Gangs(m, device));

    public static int Used(IModelView m, Entity frame) => DevicesIn(m, frame).Sum(d => ModulesOf(m, d));

    /// <summary>Whether a role goes into a box: an electrical device (an outlet, a switch, a light, a custom one), not a board, a box or a rise.</summary>
    public static bool Fits(Role role) => !role.IsSource && !role.IsRise && role.Id != Role && role.Ports.Any(p => p.Service == Services.Electrical);

    /// <summary>
    /// Where each device of a box sits in the box's own frame: the middle of its slot along X (the box's width shared by its modules,
    /// or by the modules used when more are used than it has), its front just proud of the box's front (−Y), its middle at the box's.
    /// </summary>
    public static List<(Entity Device, Vec3 Local)> Slots(IModelView m, Entity frame)
    {
        var role = Nodes.RoleOf(frame)!;
        var size = Nodes.Size(m, frame, role);
        var devices = DevicesIn(m, frame);
        var total = Math.Max(Modules(m, frame), devices.Sum(d => ModulesOf(m, d)));
        var width = size.X / total;
        var o = new List<(Entity, Vec3)>();
        double used = 0;
        foreach (var d in devices)
        {
            var k = ModulesOf(m, d);
            var ds = Nodes.RoleOf(d) is { } dr ? Nodes.Size(m, d, dr) : new Vec3(0.08, 0.04, 0.08);
            o.Add((d, new Vec3(-size.X / 2 + (used + k / 2.0) * width, -size.Y / 2 + ds.Y / 2 - Proud, (size.Z - ds.Z) / 2)));
            used += k;
        }
        return o;
    }

    /// <summary>The devices of a box put where it holds them (written only where they are not already), in its system and storey.</summary>
    public static void Settle(ICommandContext ctx, Entity frame)
    {
        var m = ctx.Model;
        var role = Nodes.RoleOf(frame)!;
        var storey = Spatial.StoreyOf(m, frame.Id)?.Id;
        foreach (var (d, local) in Slots(m, frame))
        {
            var at = Nodes.ToWorld(m, frame, role, new Vec3(local.X, local.Y, 0));
            var elevation = Nodes.Elevation(frame, role) + local.Z;
            var rotation = frame.Num("rotation");
            var system = frame.Str("systemId");
            var same = Math.Abs(d.Num("x") - at.X) < 1e-9 && Math.Abs(d.Num("y") - at.Y) < 1e-9 && Math.Abs(d.Num("rotation") - rotation) < 1e-9
                && d.NumOrNull("elevation") is { } el && Math.Abs(el - elevation) < 1e-9 && d.Str("systemId") == system && !HostedDevices.IsHosted(d);
            if (!same)
            {
                var attrs = HostedDevices.Unhosted(d);
                attrs["x"] = Math.Round(at.X, 9); attrs["y"] = Math.Round(at.Y, 9); attrs["rotation"] = rotation; attrs["elevation"] = Math.Round(elevation, 9);
                if (system != null) attrs["systemId"] = system;
                ctx.Replace(d.With(attrs: attrs));
            }
            if (storey != null && Spatial.StoreyOf(m, d.Id)?.Id != storey) Spatial.Contain(ctx, storey, d.Id);
        }
    }

    /// <summary>
    /// A device fitted into a box (<c>mep.fitDevice</c>): a new one of a role, a device type or a kind, or one already placed
    /// (<c>deviceId</c>: let go of its host, its runs moved onto the box's ports). One step; the box's modules are not a limit
    /// (an overfull box is flagged by the list and Properties).
    /// </summary>
    public static Entity Fit(ICommandContext ctx, Entity frame, JsonObject a)
    {
        var m = ctx.Model;
        if (!IsFrame(frame)) throw new CommandException($"„{frame.Name}” is not a mounting box.");
        var system = m.Get(frame.Str("systemId") ?? "") ?? throw new CommandException("The box is in no system.");
        Entity device;
        if ((string?)a["deviceId"] is { } did)
        {
            device = m.Get(did) is { } x && Nodes.IsNode(x) ? x : throw new CommandException("There is no such device.");
            if (IsFrame(device) || Nodes.RoleOf(device) is not { } dr || !Fits(dr)) throw new CommandException($"„{device.Name}” does not go into a box.");
            if (FrameOf(m, device.Id) is { } already && already.Id == frame.Id) return device;
            // Its runs come onto the box: the box is what the conduits reach.
            foreach (var (run, end, _) in Runs.OnNode(m, device.Id).ToList()) Runs.Connect(ctx, run, end, frame, null);
            ctx.Replace(m.Get(device.Id)!.With(attrs: HostedDevices.Unhosted(m.Get(device.Id)!)));
        }
        else
        {
            var type = (string?)a["typeId"] != null || (string?)a["kind"] != null ? DeviceTypes.For(ctx, (string?)a["typeId"], (string?)a["kind"]) : null;
            var role = type != null ? DeviceTypes.RoleOfSpec(type.Attrs["spec"] as JsonObject) ?? throw new CommandException($"„{type.Name}” names no role.") : Roles.Require((string?)a["role"]);
            if (!Fits(role)) throw new CommandException($"A {role.Label.ToLowerInvariant()} does not go into a box.");
            var storey = Spatial.StoreyOf(m, frame.Id)?.Id ?? throw new CommandException("The box stands on no storey.");
            var p = Nodes.Position(frame);
            var args = new JsonObject { ["x"] = p.X, ["y"] = p.Y, ["rotation"] = frame.Num("rotation") };
            if (a["name"] is { } name) args["name"] = name.DeepClone();
            else if (type != null) args["name"] = $"{type.Name} {Nodes.All(m).Count(n => DeviceTypes.TypeOf(m, n)?.Id == type.Id) + 1}";
            if (Json.Number(a["duty"]) is { } duty) args["duty"] = duty;
            device = Nodes.Place(ctx, system, role, storey, args);
            if (type != null) ctx.Relate(IfcClass.RelDefinesByType, type.Id, device.Id);
        }
        if (Json.Number(a[ModulesKey]) is { } k)
        {
            var attrs = m.Get(device.Id)!.CloneAttrs();
            attrs[ModulesKey] = Math.Max(1, Math.Round(k));
            ctx.Replace(m.Get(device.Id)!.With(attrs: attrs));
        }
        ctx.Relate(IfcClass.RelAggregates, frame.Id, device.Id);
        Settle(ctx, m.Get(frame.Id)!);
        return m.Get(device.Id)!;
    }

    public static void Register(IModuleRegistry r)
    {
        var followers = new FrameFollowers();
        r.Service<ICommandFollowUp>(followers);
        r.Service<IDeletionFollowers>(followers);
        // {frameId, role | typeId | kind | deviceId, name?, duty?, modules?} → {id}: a device into a mounting box.
        r.Command("fitDevice", "Fit device", (ctx, a) =>
        {
            var frame = ctx.Model.Get((string?)a["frameId"] ?? "") ?? throw new CommandException("Which box? (frameId)");
            return new JsonObject { ["id"] = Fit(ctx, frame, a).Id };
        });
        // {ids}: devices out of their boxes, each staying where it is, on its own.
        r.Command("takeOutDevice", "Take out of the box", (ctx, a) =>
        {
            foreach (var id in Args.Ids(a))
                if (ctx.Model.Get(id) is { } e && FrameOf(ctx.Model, e.Id) != null) ctx.Unrelate(IfcClass.RelAggregates, e.Id);
            return null;
        });
        // A plan's equipment (decision 3256): frames (the boxes and conduits, the devices in them left out) or equipment (each box's devices beside it).
        r.Command("setEquipmentView", "Equipment in plan", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("Which plan? (viewId)");
            var mode = (string?)a["mode"] ?? FramesMode;
            if (mode is not (FramesMode or EquipmentMode)) throw new CommandException("A plan shows the frames or the equipment.");
            var attrs = view.CloneAttrs();
            if (mode == FramesMode) attrs.Remove(ViewKey); else attrs[ViewKey] = mode;
            ctx.Replace(view.With(attrs: attrs));
            return null;
        });
        // {id} → the box's modules, the modules used and each device in it with its role, type, modules and load.
        r.Query("frame", (q, a) =>
        {
            var m = q.Model;
            var frame = m.Get((string?)a["id"] ?? "") is { } f && IsFrame(f) ? f : FrameOf(m, (string?)a["id"] ?? "") ?? throw new CommandException("Not a mounting box.");
            return Describe(m, frame);
        });
        r.Service<IScheduleSource>(new FrameSchedule());
    }

    /// <summary>The view attribute that says what a plan shows of boxes and their devices, and its two values.</summary>
    public const string ViewKey = "mepEquipment", FramesMode = "frames", EquipmentMode = "equipment";

    /// <summary>Whether a plan draws the devices in boxes (its equipment setting).</summary>
    public static bool ShowsEquipment(Entity view) => view.Str(ViewKey) == EquipmentMode;

    public static JsonObject Describe(IModelView m, Entity frame) => new()
    {
        ["id"] = frame.Id, ["name"] = frame.Name, ["modules"] = Modules(m, frame), ["used"] = Used(m, frame),
        ["devices"] = new JsonArray([.. DevicesIn(m, frame).Select(d => (JsonNode)new JsonObject
        {
            ["id"] = d.Id, ["name"] = d.Name, ["role"] = d.Str("role"), ["typeId"] = DeviceTypes.TypeOf(m, d)?.Id, ["type"] = DeviceTypes.TypeOf(m, d)?.Name,
            ["modules"] = ModulesOf(m, d), ["load"] = ElectricalCalc.Load(m, d),
        })]),
    };

    /// <summary>
    /// Where a device in a box draws its symbol on an equipment plan, in the box's own frame (metres as at 1:50, sized on paper): in
    /// a row along the box, in front of it (into the room), 0.3 m apart.
    /// </summary>
    public static Vec2 SymbolOffset(IModelView m, Entity frame, Entity device)
    {
        var devices = DevicesIn(m, frame);
        var i = devices.FindIndex(d => d.Id == device.Id);
        return new Vec2(0.3 * (i - (devices.Count - 1) / 2.0), -0.35);
    }
}

/// <summary>A box's devices kept in it: settled after every command that changed the box or them, deleted with it.</summary>
sealed class FrameFollowers : ICommandFollowUp, IDeletionFollowers
{
    public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
    {
        var m = ctx.Model;
        HashSet<string>? frames = null;
        foreach (var c in edit.EntityChanges)
        {
            if (c.After is not { } a || !Nodes.IsNode(a)) continue;
            if (Frames.IsFrame(a)) (frames ??= []).Add(a.Id);
            else if (Frames.FrameOf(m, a.Id) is { } f) (frames ??= []).Add(f.Id);
        }
        foreach (var c in edit.RelationChanges)
            if ((c.After ?? c.Before) is { Class: IfcClass.RelAggregates } rel && m.Get(rel.Relating) is { } w && Frames.IsFrame(w)) (frames ??= []).Add(w.Id);
        if (frames == null) return result;
        foreach (var id in frames)
            if (m.Get(id) is { } frame && Frames.IsFrame(frame)) Frames.Settle(ctx, frame);
        return result;
    }

    public void Deleting(ICommandContext ctx, IReadOnlySet<string> deleting)
    {
        foreach (var id in deleting)
            if (ctx.Model.Get(id) is { } frame && Frames.IsFrame(frame))
                foreach (var d in Frames.DevicesIn(ctx.Model, frame).Where(d => !deleting.Contains(d.Id)).ToList()) ctx.Remove(d.Id);
    }
}

/// <summary>Frames and their equipment (<c>mep-frames</c>, decision 3257): each box with its room, height and modules, a row per device in it.</summary>
public sealed class FrameSchedule : IScheduleSource
{
    public string Kind => "mep-frames";
    public string Label => "Frames and their equipment";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var rows = new List<IReadOnlyList<string>>();
        string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var frames = Nodes.All(m).Where(Frames.IsFrame).OrderBy(f => Spatial.StoreyOf(m, f.Id)?.Num("elevation") ?? 0).ThenBy(f => f.Name, StringComparer.Ordinal).ToList();
        int boxes = 0, devices = 0;
        foreach (var f in frames)
        {
            boxes++;
            var role = Nodes.RoleOf(f)!;
            var (modules, used) = (Frames.Modules(m, f), Frames.Used(m, f));
            var height = HostedDevices.IsHosted(f) ? MepEquipmentSchedule.MountText(m, f, role) : N(Nodes.Elevation(f, role));
            var room = RoomOf(m, f);
            rows.Add([f.Name, Spatial.StoreyOf(m, f.Id)?.Name ?? "", room, height, $"{used}/{modules}" + (used > modules ? " (over)" : ""), "", "", "", ""]);
            foreach (var d in Frames.DevicesIn(m, f))
            {
                devices++;
                var load = ElectricalCalc.Load(m, d);
                rows.Add(["", "", "", "", "", d.Name, Nodes.RoleOf(d)?.Label ?? "", DeviceTypes.TypeOf(m, d)?.Name ?? "", $"{Frames.ModulesOf(m, d)}" + (load > 0 ? $" · {N(load)} W" : "")]);
            }
        }
        if (rows.Count > 0) rows.Add(["Total", "", "", "", $"{boxes}", $"{devices}", "", "", ""]);
        return new ScheduleGrid(Label, ["Box", "Storey", "Room", "Height", "Modules", "Device", "Role", "Type", "Modules · load"], rows);
    }

    /// <summary>The room a box is in (its name), else empty.</summary>
    static string RoomOf(IModelView m, Entity f)
    {
        var storey = Spatial.StoreyOf(m, f.Id)?.Id;
        var p = Nodes.Position(f);
        foreach (var room in m.OfClass(Lapin.Architecture.Rooms.Class))
            if (Spatial.StoreyOf(m, room.Id)?.Id == storey && Lapin.Architecture.Rooms.Stored(room) is { } o && o.Holds(p)) return room.Name;
        return "";
    }
}
