using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// Ports of the user's own (forum chat #70, points 2 and 3; decisions 2324–2326): a node type's ports placed once on the type
/// (its <c>spec.ports</c>, instead of its role's), a node's own ports added to them (its <c>ports</c>), each anywhere on the node's
/// body, in its frame (X across, Y to its back, Z up from its bottom): <c>{key, service, flow (in, out, both), at: [x, y, z],
/// dir: [x, y, z], size?, many?}</c>. An electrical port takes several runs unless it says otherwise. Placed in 3D by a click on the
/// node's face (<c>mep.addPort</c>), edited as a list (<c>mep.setPorts</c>), taken out (<c>mep.removePort</c>): the runs on a port
/// taken out let go of it, their ends left open.
/// </summary>
public static class NodePorts
{
    static readonly ConditionalWeakTable<JsonArray, IReadOnlyList<RolePort>> Parsed = new();

    /// <summary>A stored list of ports as the role's are (read once per list).</summary>
    public static IReadOnlyList<RolePort> Read(JsonArray list) => Parsed.GetValue(list, l => Parse(l, null, strict: false));

    /// <summary>
    /// A list of ports as a command gives it, checked: keys unique and given, a service Lapin knows (or "*"), a flow, a point, a
    /// direction that is not nothing. Strict: a wrong one refused; else (stored) left out.
    /// </summary>
    public static List<RolePort> Parse(JsonNode? node, string? service, bool strict = true)
    {
        var o = new List<RolePort>();
        if (node is null) return o;
        if (node is not JsonArray arr) throw new CommandException("Ports are a list.");
        foreach (var n in arr)
        {
            try { o.Add(One(n as JsonObject ?? throw new CommandException("A port is an object: key, service, flow, at, dir."), service, o)); }
            catch (CommandException) when (!strict) { }
        }
        return o;
    }

    static RolePort One(JsonObject p, string? defaultService, List<RolePort> before)
    {
        var key = ((string?)p["key"])?.Trim() is { Length: > 0 } k ? k : throw new CommandException("A port needs a key (its name).");
        if (key.Contains('/')) throw new CommandException("A port's key has no „/”.");
        if (before.Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"Two ports named „{key}”.");
        var service = (string?)p["service"] ?? defaultService ?? throw new CommandException($"Port „{key}” needs its service.");
        if (service != "*" && !Services.All.Contains(service)) throw new CommandException($"„{service}” is not a service: {string.Join(", ", Services.All)}.");
        var flow = (string?)p["flow"] switch { "in" or null => Flow.In, "out" => Flow.Out, "both" => Flow.Both, var f => throw new CommandException($"A port's flow is in, out or both, not „{f}”.") };
        var at = Vec(p["at"]) ?? throw new CommandException($"Where is port „{key}”? at: [x, y, z].");
        var dir = Vec(p["dir"]) ?? new Vec3(0, 0, 1);
        if (dir.Length < 1e-9) throw new CommandException($"Port „{key}” needs a direction.");
        var size = Json.Number(p["size"]) ?? 0;
        if (size < 0 || size > 2) throw new CommandException("A port's size is between 0 (the system's) and 2 m.");
        var many = p["many"] is JsonValue mv && mv.TryGetValue<bool>(out var m) ? m : service == Services.Electrical;
        return new RolePort(key, service, flow, at, dir.Normalized(), size) { Many = many, Pair = (string?)p["pair"] is { Length: > 0 } pr ? pr : null, Link = (string?)p["link"] is { Length: > 0 } ln ? ln : null };
    }

    static Vec3? Vec(JsonNode? n) => n is JsonArray { Count: 3 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y && Json.Number(a[2]) is { } z ? new Vec3(x, y, z) : null;

    static JsonArray V(Vec3 v) => new(Math.Round(v.X, 6), Math.Round(v.Y, 6), Math.Round(v.Z, 6));

    /// <summary>
    /// A port's place on a node's body when the body changes size (forum topic 451), in its frame (X across and Y back, both from its
    /// middle; Z up from its bottom): on the body or inside it, it keeps its place in proportion (a port on the top stays on the top);
    /// beyond a face, it keeps its distance from that face.
    /// </summary>
    public static Vec3 Rescale(Vec3 at, Vec3 from, Vec3 to)
    {
        static double Mid(double v, double was, double now)
        {
            double a = was / 2, b = now / 2;
            if (a < 1e-9) return v;
            return Math.Abs(v) <= a + 1e-9 ? v * b / a : v + Math.Sign(v) * (b - a);
        }
        static double Up(double v, double was, double now)
        {
            if (was < 1e-9 || v < -1e-9) return v;
            return v <= was + 1e-9 ? v * now / was : v + (now - was);
        }
        return new Vec3(Mid(at.X, from.X, to.X), Mid(at.Y, from.Y, to.Y), Up(at.Z, from.Z, to.Z));
    }

    /// <summary>A node's own ports moved with its body from one size to another (forum topic 451).</summary>
    internal static void RescaleOwn(ICommandContext ctx, Entity node, Vec3 from, Vec3 to)
    {
        if (node.Attrs["ports"] is not JsonArray own || own.Count == 0 || (from - to).Length < 1e-9) return;
        var attrs = node.CloneAttrs();
        attrs["ports"] = ToJson(Read(own).Select(p => p with { At = Rescale(p.At, from, to) }));
        ctx.Replace(node.With(attrs: attrs));
    }

    /// <summary>A port as stored.</summary>
    public static JsonObject ToJson(RolePort p)
    {
        var o = new JsonObject
        {
            ["key"] = p.Key, ["service"] = p.Service, ["flow"] = p.Flow.ToString().ToLowerInvariant(), ["at"] = V(p.At), ["dir"] = V(p.Dir),
        };
        if (p.Size > 0) o["size"] = p.Size;
        o["many"] = p.Many;
        if (p.Pair != null) o["pair"] = p.Pair;
        if (p.Link != null) o["link"] = p.Link;
        return o;
    }

    public static JsonArray ToJson(IEnumerable<RolePort> ports) => new([.. ports.Select(p => (JsonNode)ToJson(p))]);

    /// <summary>Where a node's ports come from: its role, its type, or itself (by key).</summary>
    public static Dictionary<string, string> Sources(IModelView m, Entity e)
    {
        var o = new Dictionary<string, string>();
        var typePorts = DeviceTypes.SpecOf(m, e)?["ports"] as JsonArray;
        foreach (var p in typePorts != null ? Read(typePorts) : Nodes.RoleOf(e)?.Ports ?? []) o[p.Key] = typePorts != null ? "type" : "role";
        if (e.Attrs["ports"] is JsonArray own) foreach (var p in Read(own)) o[p.Key] = "node";
        return o;
    }

    /// <summary>A point of project space in the node's own frame (the inverse of <see cref="Nodes.ToWorld"/>).</summary>
    public static Vec3 ToLocal(IModelView m, Entity e, Role role, Vec3 world)
    {
        var o = Nodes.ToWorld(m, e, role, Vec3.Zero);
        var d = world - o;
        var (c, s) = (Math.Cos(Nodes.Rotation(e)), Math.Sin(Nodes.Rotation(e)));
        return new Vec3(d.X * c + d.Y * s, -d.X * s + d.Y * c, d.Z);
    }

    static Vec3 DirToLocal(Entity e, Vec3 d)
    {
        var (c, s) = (Math.Cos(Nodes.Rotation(e)), Math.Sin(Nodes.Rotation(e)));
        return new Vec3(d.X * c + d.Y * s, -d.X * s + d.Y * c, d.Z);
    }

    /// <summary>The runs on ports a node no longer has let go of them (their ends left open), and those on it followed again.</summary>
    internal static void Settle(ICommandContext ctx, string nodeId)
    {
        if (ctx.Model.Get(nodeId) is not { } node) return;
        var keys = Nodes.LocalPorts(ctx.Model, node).Select(p => p.Key).ToHashSet();
        foreach (var (run, end, port) in Runs.OnNode(ctx.Model, nodeId).ToList())
            if (!keys.Contains(port)) Runs.Disconnect(ctx, run, end);
        Runs.RefollowOn(ctx, nodeId);
    }

    internal static void SettleType(ICommandContext ctx, string typeId)
    {
        foreach (var e in ctx.Model.RelatedOf(typeId, IfcClass.RelDefinesByType).ToList()) if (Nodes.IsNode(e)) Settle(ctx, e.Id);
    }

    /// <summary>A type's ports, written (null: back to its role's).</summary>
    public static void SetTypePorts(ICommandContext ctx, Entity type, JsonArray? ports)
    {
        var attrs = type.CloneAttrs();
        var spec = (attrs["spec"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        if (ports == null) spec.Remove("ports"); else spec["ports"] = ports;
        attrs["spec"] = spec;
        ctx.Replace(type.With(attrs: attrs));
        SettleType(ctx, type.Id);
    }

    static void SetNodePorts(ICommandContext ctx, Entity node, JsonArray? ports)
    {
        var attrs = node.CloneAttrs();
        if (ports == null || ports.Count == 0) attrs.Remove("ports"); else attrs["ports"] = ports;
        ctx.Replace(node.With(attrs: attrs));
        Settle(ctx, node.Id);
    }

    /// <summary>The ports a type starts with when one is added to it: its own, else its role's.</summary>
    static List<RolePort> TypePorts(IModelView m, Entity type)
    {
        var spec = type.Attrs["spec"] as JsonObject;
        if (spec?["ports"] is JsonArray own) return [.. Read(own)];
        return [.. DeviceTypes.RoleOfSpec(spec)?.Ports ?? []];
    }

    static Entity NodeArg(IModelView m, string? id) =>
        m.Get(id ?? "") is { } e && Nodes.IsNode(e) ? e : throw new CommandException("Which MEP node?");

    public static void Register(IModuleRegistry r)
    {
        // A node's own ports ({id: a node, ports}) or a device type's ({id: a type, ports; null: its role's}), the whole list.
        r.Command("setPorts", "Ports", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which node or device type?");
            if (e.Class == DeviceTypes.Class)
            {
                var service = DeviceTypes.RoleOfSpec(e.Attrs["spec"] as JsonObject)?.Ports.FirstOrDefault()?.Service;
                SetTypePorts(ctx, e, a["ports"] is JsonArray l ? ToJson(Parse(l, service is "*" ? null : service)) : null);
                return null;
            }
            if (!Nodes.IsNode(e)) throw new CommandException("Only an MEP node or a device type has ports.");
            var system = Runs.SystemOf(ctx.Model, e) ?? ctx.Model.Get(e.Str("systemId") ?? "");
            var list = Parse(a["ports"], system != null ? Systems.Service(system) : null);
            var inherited = Nodes.LocalPorts(ctx.Model, e.With(attrs: Without(e, "ports"))).Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (list.FirstOrDefault(p => inherited.Contains(p.Key)) is { } same) throw new CommandException($"„{e.Name}” has a port „{same.Key}” already.");
            SetNodePorts(ctx, e, ToJson(list));
            return null;
        });

        // A port placed on a node where its face was clicked ({id, at: [x, y, z] in project space, normal?, key?, service?, flow?, size?,
        // many?, onType?}): on the node's type when it has one (placed once for every node of it), else on the node; → {key}.
        r.Command("addPort", "Add port", (ctx, a) =>
        {
            var e = NodeArg(ctx.Model, (string?)a["id"]);
            var role = Nodes.RoleOf(e)!;
            var at = Vec(a["at"]) ?? throw new CommandException("Where? at: [x, y, z].");
            var local = ToLocal(ctx.Model, e, role, at);
            var dir = Vec(a["normal"]) is { } nv && nv.Length > 1e-9 ? DirToLocal(e, nv.Normalized()) : new Vec3(0, 0, 1);
            var type = DeviceTypes.TypeOf(ctx.Model, e);
            var onType = a["onType"] is JsonValue ov && ov.TryGetValue<bool>(out var ot) ? ot : type != null;
            if (onType && type == null) throw new CommandException($"„{e.Name}” has no device type: the port goes on the node itself.");
            var all = Nodes.LocalPorts(ctx.Model, e).Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var key = ((string?)a["key"])?.Trim() is { Length: > 0 } k ? k : Enumerable.Range(1, 999).Select(i => $"p{i}").First(x => !all.Contains(x));
            if (all.Contains(key)) throw new CommandException($"„{e.Name}” has a port „{key}” already.");
            var system = ctx.Model.Get(e.Str("systemId") ?? "");
            var spec = new JsonObject
            {
                ["key"] = key, ["service"] = (string?)a["service"] ?? (system != null ? Systems.Service(system) : role.Ports.FirstOrDefault()?.Service ?? Services.Electrical),
                ["flow"] = (string?)a["flow"] ?? "both", ["at"] = V(local), ["dir"] = V(dir),
            };
            foreach (var x in new[] { "size", "many" }) if (a[x] != null) spec[x] = a[x]!.DeepClone();
            var port = Parse(new JsonArray(spec), null).Single();
            if (onType)
            {
                // Clicked on a node of its own size: the type's ports, the new one with them, put back on the type's box (forum topic 451).
                var box = DeviceTypes.TypeBox(ctx.Model, e, role);
                var size = TerminalMounting.Takes(role) ? box : Nodes.Size(ctx.Model, e, role);
                var typeKeys = TypePorts(ctx.Model, type!).Select(p => p.Key).ToHashSet();
                var seen = Nodes.LocalPorts(ctx.Model, e).Where(p => typeKeys.Contains(p.Key));
                SetTypePorts(ctx, type!, ToJson([.. seen.Append(port).Select(p => p with { At = Rescale(p.At, size, box) })]));
            }
            else
            {
                var own = e.Attrs["ports"] is JsonArray o ? Read(o).ToList() : [];
                SetNodePorts(ctx, e, ToJson([.. own, port]));
            }
            return new JsonObject { ["key"] = key, ["onType"] = onType };
        });

        // A port taken out ({id: a node, key}): the node's own, else its type's (onType), the runs on it letting go.
        r.Command("removePort", "Remove port", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which node or device type?");
            var key = (string?)a["key"] ?? throw new CommandException("Which port?");
            if (e.Class == DeviceTypes.Class)
            {
                var ports = TypePorts(ctx.Model, e);
                if (ports.RemoveAll(p => p.Key == key) == 0) throw new CommandException($"„{e.Name}” has no port „{key}”.");
                SetTypePorts(ctx, e, ToJson(ports));
                return null;
            }
            if (!Nodes.IsNode(e)) throw new CommandException("Only an MEP node or a device type has ports.");
            var source = Sources(ctx.Model, e).GetValueOrDefault(key) ?? throw new CommandException($"„{e.Name}” has no port „{key}”.");
            if (source == "node")
            {
                SetNodePorts(ctx, e, ToJson(Read((JsonArray)e.Attrs["ports"]!).Where(p => p.Key != key)));
                return null;
            }
            var type = DeviceTypes.TypeOf(ctx.Model, e) ?? throw new CommandException($"Port „{key}” is the {Nodes.RoleOf(e)!.Label.ToLowerInvariant()}'s own: give the node a device type to change its ports.");
            var list = TypePorts(ctx.Model, type);
            list.RemoveAll(p => p.Key == key);
            SetTypePorts(ctx, type, ToJson(list));
            return null;
        });
    }

    static JsonObject Without(Entity e, string key)
    {
        var o = e.CloneAttrs();
        o.Remove(key);
        return o;
    }
}
