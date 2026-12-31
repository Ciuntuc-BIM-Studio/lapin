using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>A device type's kind: the role it is, its body and coded symbol, and its built-in values (indicative).</summary>
public sealed record DeviceKind(string Key, string Label, string Role, string Body, string Symbol, string Mounting, double Width, double Depth, double Height,
    double Mount, double Power, int Gangs = 1, bool Recess = false, int Modules = 0);

/// <summary>
/// Device types (forum topic 329, docs/plan-mep-hosted-devices.md S3, decision 1507): an outlet's, switch's or light's type
/// (<see cref="Class"/>, written to IFC as IfcOutletType, IfcSwitchingDeviceType, IfcLightFixtureType by its devices' class),
/// its <c>spec</c> holding its kind, size, mounting (wall, ceiling, floor), default height and its reference, flush box,
/// gangs, power and, optionally, a symbol of the user's own that draws it on plans instead of its set's. A device's own
/// value wins over its type's, its type's over its role's. Built-in kinds are indicative; the user's types are their own.
/// </summary>
public static class DeviceTypes
{
    public const string Class = "LapinDeviceType";

    public static readonly DeviceKind[] Kinds =
    [
        new("socket", "Socket outlet", "outlet", "plate", "outlet", "wall", 0.086, 0.045, 0.086, 0.30, 100, Recess: true),
        new("doubleSocket", "Double socket outlet", "outlet", "plate", "outlet2", "wall", 0.152, 0.045, 0.086, 0.30, 200, Gangs: 2, Recess: true),
        new("switch", "One-way switch", "switch", "plate", "switch", "wall", 0.086, 0.045, 0.086, 1.10, 0, Recess: true),
        new("switch2", "Two-gang switch", "switch", "plate", "switch2", "wall", 0.086, 0.045, 0.086, 1.10, 0, Gangs: 2, Recess: true),
        // More switches and luminaires (forum topic 563, in-app report #341; indicative sizes and powers).
        new("switch2Way", "Two-way switch", "switch", "plate", "switchTwoWay", "wall", 0.086, 0.045, 0.086, 1.10, 0, Recess: true),
        new("switchIntermediate", "Intermediate switch", "switch", "plate", "switchIntermediate", "wall", 0.086, 0.045, 0.086, 1.10, 0, Recess: true),
        new("pushButton", "Push-button switch", "switch", "plate", "pushButton", "wall", 0.086, 0.045, 0.086, 1.10, 0, Recess: true),
        new("dimmer", "Dimmer", "switch", "plate", "dimmer", "wall", 0.086, 0.045, 0.086, 1.10, 0, Recess: true),
        new("downlight", "Downlight", "light", "downlight", "downlight", "ceiling", 0.09, 0.09, 0.03, 0, 8),
        new("spotlight", "LED spotlight", "light", "downlight", "downlight", "ceiling", 0.11, 0.11, 0.05, 0, 12),
        new("pendant", "Pendant", "light", "pendant", "light", "ceiling", 0.35, 0.35, 0.8, 0, 40),
        new("linear", "Linear luminaire", "light", "linear", "linear", "ceiling", 1.2, 0.07, 0.06, 0, 36),
        new("trackLight", "Track light", "light", "linear", "linear", "ceiling", 1.0, 0.05, 0.08, 0, 30),
        new("ceilingPanel", "LED ceiling panel 600×600", "light", "linear", "linear", "ceiling", 0.60, 0.60, 0.03, 0, 36),
        // Mounting boxes (forum topic 451, decision 3255): flush boxes by their modules; indicative sizes.
        new("box1", "Round flush box", Frames.Role, "role", "frame", "wall", 0.068, 0.05, 0.068, 0.30, 0, Recess: true, Modules: 1),
        new("box3", "Flush box, 3 modules", Frames.Role, "role", "frame", "wall", 0.108, 0.05, 0.07, 0.30, 0, Recess: true, Modules: 3),
        new("box4", "Flush box, 4 modules", Frames.Role, "role", "frame", "wall", 0.13, 0.05, 0.075, 0.30, 0, Recess: true, Modules: 4),
        new("box7", "Flush box, 7 modules", Frames.Role, "role", "frame", "wall", 0.196, 0.05, 0.075, 0.30, 0, Recess: true, Modules: 7),
        new("wallLight", "Wall light", "light", "wallLight", "wallLight", "wall", 0.2, 0.12, 0.15, 2.0, 15),
        new("emergencyLight", "Emergency exit light", "light", "wallLight", "wallLight", "wall", 0.30, 0.06, 0.15, 2.3, 5),
        new("floodlight", "Outdoor floodlight", "light", "wallLight", "wallLight", "wall", 0.22, 0.10, 0.18, 2.6, 50),
        // A node of the user's own (decisions 2324–2326): any role (a cabinet, a junction box, a pump), its body a part of the Parts
        // editor, its ports placed on it once; the role says its IFC class and what it is in its system.
        new(NodeKind, "Custom node", "panel", "role", "", "wall", 0.4, 0.15, 0.5, 1.2, 0),
    ];

    public const string NodeKind = "node";

    /// <summary>The role a type's devices are: a custom node's own, else its kind's.</summary>
    public static Role? RoleOfSpec(JsonObject? spec) =>
        (string?)spec?["kind"] == NodeKind && Roles.Get((string?)spec?["role"]) is { } own ? own : Kind((string?)spec?["kind"]) is { } k ? Roles.Get(k.Role) : null;

    /// <summary>
    /// A type's part (made in the Parts editor) as its body, at the part's defaults: its bodies and their box in the part's frame. Null
    /// when the type names none, or Studio is not there to build it.
    /// </summary>
    public static (IReadOnlyList<(string Name, string? Material, Solid Solid)> Bodies, Vec3 Min, Vec3 Max)? PartOf(IModelView m, JsonObject? spec, IServices? services = null)
    {
        if ((string?)spec?["part"] is not { Length: > 0 } id || PartBodySource.Current?.Bodies(m, id, services) is not { Count: > 0 } bodies) return null;
        var boxes = bodies.Select(b => Measure.Bounds(b.Solid)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
        if (boxes.Count == 0) return null;
        return (bodies, new Vec3(boxes.Min(b => b.Min.X), boxes.Min(b => b.Min.Y), boxes.Min(b => b.Min.Z)), new Vec3(boxes.Max(b => b.Max.X), boxes.Max(b => b.Max.Y), boxes.Max(b => b.Max.Z)));
    }

    public static DeviceKind? Kind(string? key) => Kinds.FirstOrDefault(k => k.Key == key);

    public static Entity? TypeOf(IModelView m, Entity e) => Types.Of(m, e, Class);
    static int Uses(IModelView m, Entity t) => m.RelatedOf(t.Id, IfcClass.RelDefinesByType).Count();
    public static JsonObject? SpecOf(IModelView m, Entity e) => TypeOf(m, e)?.Attrs["spec"] as JsonObject;
    public static DeviceKind? KindOf(IModelView m, Entity e) => Kind((string?)SpecOf(m, e)?["kind"]);

    static double? N(JsonObject? s, string k) => Json.Number(s?[k]);

    /// <summary>A node's size: its own, else its type's, else its role's.</summary>
    public static Vec3 Size(IModelView m, Entity e, Role role)
    {
        var s = SpecOf(m, e);
        // A part's body (decision 2324): its own box, whatever the type or the node say.
        if (PartOf(m, s) is { } part) return part.Max - part.Min;
        // The role's box as the node is mounted (an air terminal on a wall: its face turned up, GitHub #194).
        var d = TerminalMounting.DefaultSize(e, role);
        return new(e.NumOrNull("width") ?? N(s, "width") ?? d.X, e.NumOrNull("depth") ?? N(s, "depth") ?? d.Y, e.NumOrNull("height") ?? N(s, "height") ?? d.Z);
    }

    /// <summary>
    /// The box a node's type or role ports are placed against (forum topic 451): its type's when the type places its own ports (its
    /// part's box, else the type's width, depth, height), else its role's as it is mounted. A node of another size has them moved with
    /// its body (<see cref="NodePorts.Rescale"/>).
    /// </summary>
    public static Vec3 PortsBasis(IModelView m, Entity e, Role role) =>
        SpecOf(m, e)?["ports"] is JsonArray ? TypeBox(m, e, role) : TerminalMounting.DefaultSize(e, role);

    /// <summary>The box of a node's type: its part's, else the type's width, depth, height over its role's.</summary>
    public static Vec3 TypeBox(IModelView m, Entity e, Role role)
    {
        var s = SpecOf(m, e);
        var d = TerminalMounting.DefaultSize(e, role);
        if (PartOf(m, s) is { } part) return part.Max - part.Min;
        return new(N(s, "width") ?? d.X, N(s, "depth") ?? d.Y, N(s, "height") ?? d.Z);
    }

    /// <summary>The type's default mounting height, null when it has no type (the role's then).</summary>
    public static double? Mount(IModelView m, Entity e) => N(SpecOf(m, e), "mount");
    public static string? MountFrom(IModelView m, Entity e) => (string?)SpecOf(m, e)?["mountFrom"];
    public static bool Recess(IModelView m, Entity e) => e.Attrs[HostedDevices.RecessKey] is JsonValue v && v.TryGetValue<bool>(out var own) ? own
        : SpecOf(m, e)?["recess"] is JsonValue t && t.TryGetValue<bool>(out var b) ? b : e.Str("role") == Frames.Role;
    public static double? Power(IModelView m, Entity e) => e.NumOrNull("duty") ?? N(SpecOf(m, e), "power");
    public static int Gangs(IModelView m, Entity e) => (int)(N(SpecOf(m, e), "gangs") ?? 1);
    public static string? Mounting(IModelView m, Entity e) => (string?)SpecOf(m, e)?["mounting"];

    /// <summary>A new spec of a kind, with what is given over it.</summary>
    public static JsonObject NewSpec(DeviceKind k, JsonObject? given)
    {
        var s = new JsonObject
        {
            ["kind"] = k.Key, ["mounting"] = k.Mounting, ["width"] = k.Width, ["depth"] = k.Depth, ["height"] = k.Height,
            ["mount"] = k.Mount, ["power"] = k.Power, ["gangs"] = k.Gangs, ["recess"] = k.Recess,
        };
        if (k.Modules > 0) s[Frames.ModulesKey] = k.Modules;
        foreach (var (key, v) in given ?? []) if (key != "kind" && v != null) s[key] = v.DeepClone();
        // A custom node is of the role given (a consumer unit's by default), its ports its role's until the user places its own.
        if (k.Key == NodeKind)
        {
            var role = Roles.Get((string?)s["role"]) ?? Roles.Require(k.Role);
            s["role"] = role.Id;
            if (s["ports"] == null) s["ports"] = NodePorts.ToJson(role.Ports);
        }
        return Check(s);
    }

    static JsonObject Check(JsonObject s)
    {
        foreach (var k in new[] { "width", "depth", "height" })
            if (N(s, k) is not { } v || v < 0.005 || v > 5) throw new CommandException("A device's width, depth and height are between 5 mm and 5 m.");
        if ((string?)s["mounting"] is not ("wall" or "ceiling" or "floor")) throw new CommandException("A device type is mounted on a wall, a ceiling or a floor.");
        if ((string?)s["mountFrom"] is { } f && !HostedDevices.From.Contains(f)) throw new CommandException("A height is measured from the floor or the level.");
        if ((string?)s["kind"] == NodeKind && Roles.Get((string?)s["role"]) is not { IsRise: false }) throw new CommandException($"A custom node is of a role: {string.Join(", ", Roles.All.Where(r => !r.IsRise).Select(r => r.Id))}.");
        if (s["ports"] is { } ports)
        {
            var service = RoleOfSpec(s)?.Ports.FirstOrDefault()?.Service;
            s["ports"] = NodePorts.ToJson(NodePorts.Parse(ports, service is "*" ? null : service));
        }
        if (s["part"] is { } part && part.GetValueKind() != System.Text.Json.JsonValueKind.String) throw new CommandException("A type's part is named by its id.");
        return s;
    }

    static string Unique(IModelView m, string name)
    {
        var taken = m.OfClass(Class).Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name)) return name;
        for (var i = 2; ; i++) if (!taken.Contains($"{name} {i}")) return $"{name} {i}";
    }

    public static Entity Create(IEdit edit, DeviceKind k, string? name, JsonObject? given)
    {
        var t = new Entity(edit.NewId(), Class, Unique(edit.Model, string.IsNullOrWhiteSpace(name) ? k.Label : name.Trim()), new JsonObject { ["spec"] = NewSpec(k, given) });
        edit.Add(t);
        return t;
    }

    /// <summary>The type asked for, or the project's first of the kind (made when missing).</summary>
    public static Entity For(IEdit edit, string? typeId, string? kind)
    {
        if (typeId != null) return edit.Model.Get(typeId) is { Class: Class } t ? t : throw new CommandException("There is no such device type.");
        var k = Kind(kind) ?? throw new CommandException($"A device type is one of {string.Join(", ", Kinds.Select(x => x.Key))}.");
        return edit.Model.OfClass(Class).FirstOrDefault(t => (string?)(t.Attrs["spec"] as JsonObject)?["kind"] == k.Key) ?? Create(edit, k, null, null);
    }

    // ─── Bodies ─────────────────────────────────────────────────────────────

    /// <summary>
    /// The body of a typed device by its kind, in the node's frame (X across, Y back to the wall, Z up from its elevation): a
    /// switch's or socket's plate on the face with its rocker or sockets; a downlight's trim; a pendant's cable and shade; a
    /// linear luminaire's profile; a wall light's backplate and shade. Null: no typed body (the role's).
    /// </summary>
    public static List<Bodies.Piece>? Body(IModelView m, Entity e, Role role, Vec3 size, IServices? services = null)
    {
        // A part of the Parts editor (decision 2324): its bodies centred on the node's point across and back, standing on its bottom.
        if (PartOf(m, SpecOf(m, e), services) is { } part)
        {
            var shift = new Vec3(-(part.Min.X + part.Max.X) / 2, -(part.Min.Y + part.Max.Y) / 2, -part.Min.Z);
            return [.. part.Bodies.Select((b, i) => new Bodies.Piece($"part:{i}", b.Name, b.Material == "glass" ? "#a9c6d6" : "#b9bdc3",
                SolidBuilder.Transform(b.Solid, p => Nodes.ToWorld(m, e, role, p + shift))))];
        }
        if (KindOf(m, e) is not { } k) return null;
        double w = size.X / 2, d = size.Y / 2, h = size.Z;
        Vec3 L(double x, double y, double z) => Nodes.ToWorld(m, e, role, new Vec3(x, y, z));
        var o = new List<Bodies.Piece>();
        void Block(string key, string label, string color, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            Vec2[] fp = [L(x0, y0, 0).Xy, L(x1, y0, 0).Xy, L(x1, y1, 0).Xy, L(x0, y1, 0).Xy];
            if (Polygon2.SignedArea(fp) < 0) Array.Reverse(fp);
            if (Prism.ExtrudeFootprint(fp, L(0, 0, z0).Z, z1 - z0, "body") is { } s) o.Add(new(key, label, color, s));
        }
        void Disc(string key, string label, string color, double r, double z0, double z1, double x = 0)
        {
            if (Pipes.Tube(L(x, 0, z0), L(x, 0, z1), r, 0, "body") is { } s) o.Add(new(key, label, color, s));
        }
        const string White = "#eceae6", Dark = "#4a4f55", Warm = "#f3e6c4";
        switch (k.Body)
        {
            case "plate":
            {
                // The plate against the face (its back at +d), the rockers or sockets proud of it.
                const double t = 0.009;
                Block("plate", "Plate", White, -w, w, d - t, d, 0, h);
                var gangs = Math.Max(1, Gangs(m, e));
                var gw = 2 * w / gangs;
                for (var i = 0; i < gangs; i++)
                {
                    var cx = -w + gw * (i + 0.5);
                    if (k.Role != "outlet") Block($"rocker:{i}", $"Rocker {i + 1}", "#f7f6f3", cx - gw * 0.35, cx + gw * 0.35, d - t - 0.006, d - t, h * 0.2, h * 0.8);
                }
                if (k.Role == "outlet")
                    for (var i = 0; i < gangs; i++)
                    {
                        var cx = -w + gw * (i + 0.5);
                        // A socket's face, a shallow round boss proud of the plate.
                        if (Pipes.Tube(L(cx, d - t, h / 2), L(cx, d - t - 0.005, h / 2), Math.Min(gw, h) * 0.3, 0, "body") is { } s) o.Add(new($"socket:{i}", $"Socket {i + 1}", "#d8d6d1", s));
                    }
                break;
            }
            case "downlight":
                Disc("trim", "Trim", White, w, h - 0.008, h);
                Disc("lens", "Lens", Warm, w * 0.75, h - 0.012, h - 0.008);
                break;
            case "pendant":
            {
                // The cable from the ceiling down to the shade, the shade at the bottom.
                var shade = Math.Min(0.25, h * 0.5);
                if (Pipes.Tube(L(0, 0, shade), L(0, 0, h), 0.004, 8, "body") is { } c) o.Add(new("cable", "Cable", Dark, c));
                Disc("shade", "Shade", White, w, 0, shade);
                break;
            }
            case "linear":
                Block("profile", "Profile", "#c9ccd1", -w, w, -d, d, h * 0.3, h);
                Block("diffuser", "Diffuser", Warm, -w + 0.01, w - 0.01, -d + 0.005, d - 0.005, 0, h * 0.3);
                break;
            case "wallLight":
                Block("back", "Backplate", White, -w * 0.5, w * 0.5, d - 0.012, d, h * 0.2, h * 0.8);
                Block("shade", "Shade", Warm, -w, w, -d, d - 0.012, 0, h);
                break;
            default:
                return null;
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>Devices given type <paramref name="t"/>: its role must be theirs; each settled on its host and its ports again.</summary>
    static void Retype(ICommandContext ctx, Entity t, IEnumerable<string> ids)
    {
        var role = RoleOfSpec(t.Attrs["spec"] as JsonObject)!;
        foreach (var id in ids)
        {
            var e = ctx.Model.Get(id) is { } n && Nodes.IsNode(n) ? n : throw new CommandException("Only an MEP device takes a device type.");
            if (e.Str("role") != role.Id) throw new CommandException($"„{t.Name}” is a type of {role.Id}, not of „{e.Name}”.");
            ctx.Relate(IfcClass.RelDefinesByType, t.Id, e.Id);
            if (ctx.Model.Get(e.Id) is { } now && HostedDevices.IsHosted(now)) HostedDevices.Settle(ctx, now);
            NodePorts.Settle(ctx, e.Id);
        }
    }

    // ─── Commands ───────────────────────────────────────────────────────────

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Device type", [], "#c8b48a", Kind: "type"));
        r.Catalog("deviceKinds", new JsonArray([.. Kinds.Select(k => (JsonNode)new JsonObject
        {
            ["key"] = k.Key, ["label"] = k.Label, ["role"] = k.Role, ["mounting"] = k.Mounting, ["spec"] = NewSpec(k, null),
        })]));
        // A device type: {kind, name?, spec?} → {id}; a duplicate {id, name?}.
        r.Command("createDeviceType", "New device type", (ctx, a) =>
        {
            var k = Kind((string?)a["kind"]) ?? throw new CommandException($"A device type is one of {string.Join(", ", Kinds.Select(x => x.Key))}.");
            return new JsonObject { ["id"] = Create(ctx, k, (string?)a["name"], a["spec"] as JsonObject).Id };
        });
        r.Command("duplicateDeviceType", "Duplicate device type", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such device type.");
            var copy = new Entity(ctx.NewId(), Class, Unique(ctx.Model, (string?)a["name"] is { Length: > 0 } n ? n : t.Name + " copy"), t.CloneAttrs());
            ctx.Add(copy);
            return new JsonObject { ["id"] = copy.Id };
        });
        // A part of the Parts editor made a node (decisions 2324–2326): {partId, role, name?, mounting?} → {id}, a custom node type with the
        // part as its body and the role's ports moved onto the part's box in proportion, to be placed again where they belong.
        r.Command("deviceTypeFromPart", "Node type from part", (ctx, a) =>
        {
            var partId = (string?)a["partId"] ?? throw new CommandException("Which part?");
            var role = Roles.Require((string?)a["role"]);
            var given = new JsonObject { ["role"] = role.Id, ["part"] = partId, ["mounting"] = (string?)a["mounting"] ?? "floor", ["mount"] = 0 };
            var part = PartOf(ctx.Model, given, ctx.Services) ?? throw new CommandException("That is not a part of the Parts editor with a body (Studio makes it).");
            var size = part.Max - part.Min;
            given["width"] = Math.Max(0.005, size.X); given["depth"] = Math.Max(0.005, size.Y); given["height"] = Math.Max(0.005, size.Z);
            Vec3 Scale(Vec3 p) => new(p.X * size.X / Math.Max(1e-6, role.Size.X), p.Y * size.Y / Math.Max(1e-6, role.Size.Y), p.Z * size.Z / Math.Max(1e-6, role.Size.Z));
            given["ports"] = NodePorts.ToJson(role.Ports.Select(p => p with { At = Scale(p.At) }));
            var name = (string?)a["name"] is { Length: > 0 } n ? n : ctx.Model.Get(partId)?.Name;
            return new JsonObject { ["id"] = Create(ctx, Kind(NodeKind)!, name, given).Id };
        });
        // A type changed ({id, name?, spec?}: the keys given over its spec): every device of the type is placed again.
        r.Command("updateDeviceType", "Change device type", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such device type.");
            var attrs = t.CloneAttrs();
            var spec = (attrs["spec"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (k, v) in a["spec"] as JsonObject ?? [])
            {
                if (k == "kind") continue;
                if (k == "role" && (string?)v != (string?)spec["role"] && Uses(ctx.Model, t) > 0) throw new CommandException($"„{t.Name}” has devices placed: its role stays (a new type takes another).");
                if (v == null) spec.Remove(k); else spec[k] = v.DeepClone();
            }
            // Its box changed and its own ports not given: they move with its body (forum topic 451).
            if (spec["ports"] is JsonArray placed && (a["spec"] as JsonObject)?["ports"] == null && RoleOfSpec(spec) is { } sr && PartOf(ctx.Model, spec) == null)
            {
                var old = t.Attrs["spec"] as JsonObject;
                Vec3 Box(JsonObject? s) => new(N(s, "width") ?? sr.Size.X, N(s, "depth") ?? sr.Size.Y, N(s, "height") ?? sr.Size.Z);
                var (was, now) = (Box(old), Box(spec));
                if ((was - now).Length > 1e-9) spec["ports"] = NodePorts.ToJson(NodePorts.Read(placed).Select(p => p with { At = NodePorts.Rescale(p.At, was, now) }));
            }
            attrs["spec"] = Check(spec);
            var name = (string?)a["name"] is { Length: > 0 } nm ? nm.Trim() : t.Name;
            ctx.Replace(new Entity(t.Id, t.Class, name, attrs, t.PredefinedType));
            foreach (var n in Nodes.All(ctx.Model).Where(n => TypeOf(ctx.Model, n)?.Id == t.Id).ToList())
                if (HostedDevices.IsHosted(n)) HostedDevices.Settle(ctx, n);
            // Its ports changed: the runs on a port gone let go of it, the others follow theirs.
            NodePorts.SettleType(ctx, t.Id);
            return null;
        });
        // Devices given a type ({ids, typeId}): its kind's role must be theirs.
        r.Command("setDeviceType", "Change type", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["typeId"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such device type.");
            Retype(ctx, t, Args.Ids(a));
            return null;
        });
        // A type made by mistake taken out (forum topic 451, item 3): {id, replaceWith?}. Refused while devices are of it, unless
        // replaceWith, another type of its role, takes them (their ids kept); one step.
        r.Command("deleteDeviceType", "Delete device type", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such device type.");
            var devices = ctx.Model.RelatedOf(t.Id, IfcClass.RelDefinesByType).Select(d => d.Id).ToList();
            if ((string?)a["replaceWith"] is { Length: > 0 } wid)
            {
                var w = ctx.Model.Get(wid) is { Class: Class } y ? y : throw new CommandException("There is no such device type to take its place.");
                if (w.Id == t.Id) throw new CommandException("A type cannot take its own place.");
                if (RoleOfSpec(w.Attrs["spec"] as JsonObject)?.Id != RoleOfSpec(t.Attrs["spec"] as JsonObject)?.Id)
                    throw new CommandException($"„{w.Name}” is a type of another role: its devices take a type of their own role.");
                Retype(ctx, w, devices);
            }
            else if (devices.Count > 0)
                throw new CommandException($"„{t.Name}” is used by {devices.Count} device{(devices.Count == 1 ? "" : "s")}: choose a type of its role to take its place, or delete them first.");
            ctx.Remove(t.Id);
            return null;
        });
    }
}
