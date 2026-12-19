using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>A port of a placed node, in project space: where it is, which way it faces, what it takes, whether something is on it.</summary>
public sealed record NodePort(string NodeId, RolePort Port, Vec3 At, Vec3 Dir);

/// <summary>
/// A node of a system: a source, an endpoint, a fitting on a run, a rise or
/// drop, a cap (<see cref="Roles"/>), placed on a storey in plan with a
/// rotation and an elevation (its bottom over the storey). Its IFC class is
/// its role's; <c>role</c> and <c>systemId</c> say the rest. Its body is a
/// box of its size with a stub at each port, until a library element is
/// mapped to it; its plan symbol is the role's.
/// </summary>
public static class Nodes
{
    public static readonly string[] Classes = [.. Roles.All.Select(r => r.IfcClass).Distinct()];

    public static Role? RoleOf(Entity e) => Roles.Get(e.Str("role"));
    public static bool IsNode(Entity e) => e.Attrs.ContainsKey("role") && e.Attrs.ContainsKey("systemId") && RoleOf(e) != null;
    public static IEnumerable<Entity> Of(IModelView m, string systemId) => Classes.SelectMany(m.OfClass).Where(e => IsNode(e) && e.Str("systemId") == systemId);
    public static IEnumerable<Entity> All(IModelView m) => Classes.SelectMany(m.OfClass).Where(IsNode);

    public static Vec2 Position(Entity e) => new(e.Num("x"), e.Num("y"));
    public static double Rotation(Entity e) => e.Num("rotation") * Math.PI / 180;
    /// <summary>A node's size: its own, else its device type's (decision 1507), else its role's.</summary>
    public static Vec3 Size(IModelView m, Entity e, Role role) => DeviceTypes.Size(m, e, role);
    public static Vec3 Size(Entity e, Role role)
    {
        var d = TerminalMounting.DefaultSize(e, role);
        return new(e.NumOrNull("width") ?? d.X, e.NumOrNull("depth") ?? d.Y, e.NumOrNull("height") ?? d.Z);
    }
    public static double Elevation(Entity e, Role role) => e.NumOrNull("elevation") ?? role.Elevation;

    /// <summary>The storey's elevation under the node (0 when it stands on none).</summary>
    public static double StoreyZ(IModelView m, Entity e) => Spatial.Elevation(m, e);

    /// <summary>A node's own point into project space: turned by its rotation about its origin, raised by its elevation over its storey.</summary>
    public static Vec3 ToWorld(IModelView m, Entity e, Role role, Vec3 local)
    {
        var p = Position(e);
        var (c, s) = (Math.Cos(Rotation(e)), Math.Sin(Rotation(e)));
        return new Vec3(p.X + local.X * c - local.Y * s, p.Y + local.X * s + local.Y * c, StoreyZ(m, e) + Elevation(e, role) + local.Z);
    }

    static Vec3 TurnDir(Entity e, Vec3 d)
    {
        var (c, s) = (Math.Cos(Rotation(e)), Math.Sin(Rotation(e)));
        return new Vec3(d.X * c - d.Y * s, d.X * s + d.Y * c, d.Z);
    }

    /// <summary>
    /// The node's ports in its own frame: its type's when the type has its own (placed once on it, decision 2325), else its role's;
    /// then the node's own (<c>ports</c>, a connection point anywhere on its body). A node of its own size has its type's or role's
    /// ports moved with its body (forum topic 451: a consumer unit made taller keeps its top port on its top); its own ports are moved
    /// when it is resized (<see cref="MepPlacement.Updated"/>).
    /// </summary>
    public static IReadOnlyList<RolePort> LocalPorts(IModelView m, Entity e)
    {
        if (RoleOf(e) is not { } role) return [];
        IReadOnlyList<RolePort> basis = DeviceTypes.SpecOf(m, e)?["ports"] is JsonArray typePorts ? NodePorts.Read(typePorts) : role.Ports;
        // An air terminal's ports are placed by its mounting at its size (TerminalMounting.Port).
        if (!TerminalMounting.Takes(role) && basis.Count > 0)
        {
            var (from, to) = (DeviceTypes.PortsBasis(m, e, role), Size(m, e, role));
            if ((from - to).Length > 1e-9) basis = [.. basis.Select(p => p with { At = NodePorts.Rescale(p.At, from, to) })];
        }
        return e.Attrs["ports"] is JsonArray own && own.Count > 0 ? [.. basis, .. NodePorts.Read(own).Where(p => !basis.Any(b => b.Key == p.Key))] : basis;
    }

    /// <summary>The node's ports in project space. A rise's top port stands at the elevation it goes to.</summary>
    public static IReadOnlyList<NodePort> Ports(IModelView m, Entity e)
    {
        var role = RoleOf(e);
        if (role == null) return [];
        var o = new List<NodePort>();
        // An air terminal's ports as it is mounted (on a wall: at its back; on a floor: under it).
        var mounted = TerminalMounting.Takes(role) ? Size(m, e, role) : (Vec3?)null;
        foreach (var rp in LocalPorts(m, e))
        {
            var p = mounted is { } ms ? TerminalMounting.Port(e, role, rp, ms) : rp;
            var at = ToWorld(m, e, role, p.At);
            if (role.IsRise && p.Key == "top") at = new Vec3(at.X, at.Y, RiseTop(m, e));
            o.Add(new NodePort(e.Id, p, at, TurnDir(e, p.Dir)));
        }
        return o;
    }

    /// <summary>Where a rise goes to: its own elevation on the storey it names, or a plain elevation over its storey.</summary>
    public static double RiseTop(IModelView m, Entity e)
    {
        if (e.Str("toStoreyId") is { } sid && m.Get(sid) is { Class: IfcClass.BuildingStorey } s) return s.Num("elevation") + (e.NumOrNull("toElevation") ?? Elevation(e, Roles.Require("rise")));
        return StoreyZ(m, e) + (e.NumOrNull("toElevation") ?? Elevation(e, Roles.Require("rise")) + 2.0);
    }

    public static NodePort? Port(IModelView m, Entity e, string key) => Ports(m, e).FirstOrDefault(p => p.Port.Key == key);

    /// <summary>The colour of a role's body.</summary>
    public static string Color(Role role) => role.Kind switch { "source" => "#8a8f98", "inline" => "#b0803a", "rise" => "#6f7f99", _ => "#dcdcdc" };

    public static ElementGeometry? Geometry(Entity e, IModelView m, IServices? services = null)
    {
        var role = RoleOf(e);
        if (role == null) return new ElementGeometry([], Diagnostics: ["A node needs its role."]);
        var parts = new List<GeometryPart>();
        var size = Size(m, e, role);
        if (role.IsRise)
        {
            // The riser: a vertical tube between its bottom and the elevation it goes to.
            var system = m.Get(e.Str("systemId") ?? "");
            var radius = (system != null ? Systems.Of(system).Size : 0.02) / 2;
            var bottom = ToWorld(m, e, role, Vec3.Zero);
            var top = new Vec3(bottom.X, bottom.Y, RiseTop(m, e));
            if (Pipes.Tube(top.Z > bottom.Z ? bottom : top, top.Z > bottom.Z ? top : bottom, radius, 0, "riser") is { } tube)
                parts.Add(new GeometryPart("Riser", "#6f7f99", tube, null, "riser"));
        }
        else
        {
            // Its schematic volume, turned and raised as the node is.
            foreach (var piece in DeviceTypes.Body(m, e, role, size, services) ?? Bodies.Of(m, e, role, size)) parts.Add(new GeometryPart(piece.Label, piece.Color, piece.Solid, null, piece.Key));
            // A stub at each port, so the port shows and a run has something to meet.
            foreach (var p in Ports(m, e))
                if (Pipes.Tube(p.At, p.At + p.Dir * 0.05, Math.Max(0.008, (p.Port.Size > 0 ? p.Port.Size : 0.02) / 2), 8, "port") is { } stub)
                    parts.Add(new GeometryPart($"Port {p.Port.Key}", "#5a5a5a", stub, null, "port:" + p.Port.Key));
        }
        // The plan snaps to the node and to its ports, where a run starts or ends.
        return new ElementGeometry(parts, Symbol(m, e, role, size), [Position(e), .. Ports(m, e).Select(p => p.At.Xy)]);
    }

    /// <summary>
    /// The role's symbol on the plan (the engineering symbol, not the box): what the schematic shows, as the project's symbol set
    /// draws it (<see cref="MepSymbols"/>: Lapin's ISO 4067 / IEC 60617 drawing, or a symbol of the user's own), with the ports'
    /// ticks, sized on paper or at the model's size as its set says, in its system's colour.
    /// </summary>
    static List<PlanItem> Symbol(IModelView m, Entity e, Role role, Vec3 size)
    {
        var o = new List<PlanItem>();
        Vec2 P(double x, double y) => ToWorld(m, e, role, new Vec3(x, y, 0)).Xy;
        double w = size.X / 2, d = size.Y / 2;
        Vec2[] box = [P(-w, -d), P(w, -d), P(w, d), P(-w, d)];
        o.Add(new PlanItem("hit", true, box));
        var up = !role.IsRise || RiseTop(m, e) > ToWorld(m, e, role, Vec3.Zero).Z;
        var choice = MepSymbols.For(m, MepSymbols.KeyOf(e, role, !up));
        // A device type's own symbol (drawn with Drafting, Save as symbol) over its set's; else its kind's variant of Lapin's drawing (decision 1507).
        if (DeviceTypes.SpecOf(m, e) is { } typeSpec)
        {
            if ((string?)typeSpec["symbol"] is { Length: > 0 } sid && Symbols.DefOf(m, sid) is { } own) choice = new(choice.Key, choice.Entry, own, "type");
            else if (choice.Def == null && DeviceTypes.Kind((string?)typeSpec["kind"]) is { Symbol.Length: > 0 } kind) choice = choice with { Entry = choice.Entry with { Coded = kind.Symbol } };
        }
        // A device on a wall's face (decision 1502): its symbol touches the face and opens into the room, sized on paper round
        // the point on the face, so 1:50 and 1:100 both draw it against the wall. Lapin's drawing is laid with its back (the
        // side towards local +y) on the face (a switch's turned so its lever points into the room); a symbol of the user's own
        // has its insertion point on the face and its +y into the room.
        var symbolAt = P;
        var anchor = Position(e);
        // A device in a mounting box (decision 3256): drawn in a row in front of its box, round the box's point (an equipment plan draws it).
        if (Frames.FrameOf(m, e.Id) is { } frame && RoleOf(frame) is { } frameRole)
        {
            var off = Frames.SymbolOffset(m, frame, e);
            symbolAt = (x, y) => ToWorld(m, frame, frameRole, new Vec3(x + off.X, y + off.Y, 0)).Xy;
            anchor = Position(frame);
        }
        else if (HostedDevices.IsHosted(e) && HostedDevices.OnWall(e))
        {
            var off = size.Y / 2 + e.Num(HostedDevices.FaceOffsetKey);
            if (choice.Def != null) symbolAt = (x, y) => P(x, off - y);
            else
            {
                var flip = choice.Coded == "switch";
                double Y(double y) => flip ? -y : y;
                var local = SymbolItems(m, role, choice, size, (x, y) => new Vec2(x, Y(y)), up, 0).SelectMany(i => i.Points).ToList();
                var back = local.Count > 0 ? local.Max(q => q.Y) : 0;
                symbolAt = (x, y) => P(x, off + Y(y) - back);
            }
            anchor = P(0, off);
        }
        var drawn = SymbolItems(m, role, choice, size, symbolAt, up, e.Num("rotation"));
        o.AddRange(drawn);
        // A drawn symbol larger than the role's box is picked where it draws.
        if (choice.Def != null && drawn.SelectMany(i => i.Points).ToList() is { Count: > 0 } all)
        {
            var (x0, y0, x1, y1) = (all.Min(q => q.X), all.Min(q => q.Y), all.Max(q => q.X), all.Max(q => q.Y));
            o.Add(new PlanItem("hit", true, [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)]));
        }
        // The ports, as short ticks, so a run finds them by eye.
        foreach (var p in Ports(m, e))
            if (Math.Abs(p.Dir.Z) < 0.9) o.Add(new PlanItem("symbol", false, [p.At.Xy, p.At.Xy + p.Dir.Xy * 0.06]));
        // Sized on paper as a text is, so 1:50 and 1:100 print it the same size (its ticks with it), unless the role's symbol is
        // its body's real outline (a boiler, a radiator's length, a tank): drawn as at 1:50 round the node's point.
        if (choice.Paper) for (var i = 0; i < o.Count; i++) o[i] = o[i] with { Paper = new PaperAnchor(anchor, SymbolScale) };
        // In its system's colour, drawn whole wherever it is mounted (an MEP plan's symbols: their heights are for the tags).
        var system = m.Get(e.Str("systemId") ?? "") is { Class: Systems.Class } sys ? sys : null;
        var look = (system != null ? Systems.StyleOf(system) : SystemStyle.For(role.Ports.FirstOrDefault()?.Service ?? Services.Heating)).Line;
        var spec = new Lapin.Drawing.LineStyleSpec(null, look.Color, null);
        for (var i = 0; i < o.Count; i++)
            if (o[i].Kind != "hit") o[i] = o[i] with { Style = spec };
        // What a detector or a hydrant covers, a circle round it, pale and thin: a "reach", never picked, boxed or framed; drawn
        // in a view as its coverage setting says (MepPlanInView: on the selected devices only, by default).
        // A switch's leg: dashed arcs to the lights it switches, its letter by each (decision 1504).
        if (SwitchLegs.LightsOf(e).Count > 0) o.AddRange(SwitchLegs.Plan(m, e, look.Color));
        if (Coverage(e, role) is > 0 and var reach) o.Add(new PlanItem("reach", true, [.. Chords.Ring(new Vec2(0, 0), reach).Select(q => P(q.X, q.Y))], Style: new(1, Pale(look.Color), null)));
        return o;
    }

    /// <summary>
    /// What a symbol set's choice draws for a role, its points mapped by <paramref name="P"/> from the node's own frame (metres,
    /// as at 1:50 when sized on paper): a definition's strokes, fills and texts, or Lapin's coded drawing of that name.
    /// </summary>
    internal static List<PlanItem> SymbolItems(IModelView m, Role role, MepSymbolChoice choice, Vec3 size, Func<double, double, Vec2> P, bool up, double angleDeg)
    {
        if (choice.Def is { } def) return DefItems(m, def, choice.Paper, P, angleDeg);
        var o = new List<PlanItem>();
        var code = choice.Coded;
        double w = size.X / 2, d = size.Y / 2;
        Vec2[] box = [P(-w, -d), P(w, -d), P(w, d), P(-w, d)];
        // Every ring as Chords makes it (at least 24 sides): the symbols are drawn round, whatever their size.
        List<Vec2> Circle(double r) => [.. Chords.Ring(new Vec2(0, 0), r).Select(q => P(q.X, q.Y))];
        switch (code)
        {
            case "rise":
            {
                // ISO 4067: a ring; a dot for a rise (the pipe comes up to the eye), a cross for a drop.
                o.Add(new PlanItem("symbol", true, Circle(0.06)));
                if (up) o.Add(new PlanItem("heavy", true, Circle(0.015)));
                else { o.Add(new PlanItem("symbol", false, [P(-0.042, -0.042), P(0.042, 0.042)])); o.Add(new PlanItem("symbol", false, [P(-0.042, 0.042), P(0.042, -0.042)])); }
                break;
            }
            case "valve":
                o.Add(new PlanItem("symbol", true, [P(-w, -d), P(w, d), P(w, -d), P(-w, d)]));
                break;
            case "meter":
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d))));
                o.Add(new PlanItem("symbol", false, [P(-w, 0), P(-Math.Min(w, d), 0)]));
                o.Add(new PlanItem("symbol", false, [P(Math.Min(w, d), 0), P(w, 0)]));
                break;
            case "boiler":
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, -d), P(w, d)]));
                break;
            case "radiator":
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, 0), P(w, 0)]));
                break;
            case "outlet":
                o.Add(new PlanItem("symbol", true, Circle(0.05)));
                o.Add(new PlanItem("symbol", false, [P(0, 0.05), P(0, 0.12)]));
                o.Add(new PlanItem("symbol", false, [P(-0.05, 0.12), P(0.05, 0.12)]));
                break;
            case "light":
                o.Add(new PlanItem("symbol", true, Circle(0.06)));
                o.Add(new PlanItem("symbol", false, [P(-0.042, -0.042), P(0.042, 0.042)]));
                o.Add(new PlanItem("symbol", false, [P(-0.042, 0.042), P(0.042, -0.042)]));
                break;
            case "frame":
            {
                // A mounting box (decision 3255): its outline as at 1:50 on paper, and its front's line inside it.
                double fw = 0.12, fd = 0.05;
                o.Add(new PlanItem("heavy", true, [P(-fw, -fd), P(fw, -fd), P(fw, fd), P(-fw, fd)]));
                o.Add(new PlanItem("symbol", false, [P(-fw * 0.75, -fd * 0.4), P(fw * 0.75, -fd * 0.4)]));
                break;
            }
            case "switch":
                o.Add(new PlanItem("symbol", true, Circle(0.04)));
                o.Add(new PlanItem("symbol", false, [P(0.028, 0.028), P(0.1, 0.1)]));
                o.Add(new PlanItem("symbol", false, [P(0.1, 0.1), P(0.14, 0.07)]));
                break;
            // Device types' variants (decision 1507), IEC 60617-11 in spirit, drawn on paper as the others.
            case "outlet2":
                o.Add(new PlanItem("symbol", true, Circle(0.05)));
                o.Add(new PlanItem("symbol", false, [P(0, 0.05), P(0, 0.12)]));
                o.Add(new PlanItem("symbol", false, [P(-0.05, 0.12), P(0.05, 0.12)]));
                o.Add(new PlanItem("symbol", false, [P(-0.05, 0.095), P(0.05, 0.095)]));
                break;
            case "switch2":
                o.Add(new PlanItem("symbol", true, Circle(0.04)));
                o.Add(new PlanItem("symbol", false, [P(0.028, 0.028), P(0.1, 0.1)]));
                o.Add(new PlanItem("symbol", false, [P(0.1, 0.1), P(0.14, 0.07)]));
                o.Add(new PlanItem("symbol", false, [P(0.072, 0.072), P(0.112, 0.042)]));
                break;
            // Two-way and intermediate switches and the push-button (forum topic 563, in-app report #341): IEC 60617-11 in spirit.
            case "switchTwoWay":
            case "switchIntermediate":
                o.Add(new PlanItem("symbol", true, Circle(0.04)));
                foreach (var (sx, sy) in code == "switchTwoWay" ? new[] { (1.0, 1.0), (-1.0, -1.0) } : [(1.0, 1.0), (-1.0, -1.0), (1.0, -1.0), (-1.0, 1.0)])
                {
                    o.Add(new PlanItem("symbol", false, [P(0.028 * sx, 0.028 * sy), P(0.1 * sx, 0.1 * sy)]));
                    o.Add(new PlanItem("symbol", false, [P(0.1 * sx, 0.1 * sy), P(0.14 * sx, 0.07 * sy)]));
                }
                break;
            case "pushButton":
                o.Add(new PlanItem("symbol", true, Circle(0.04)));
                o.Add(new PlanItem("symbol", true, Circle(0.02)));
                break;
            case "dimmer":
                o.Add(new PlanItem("symbol", true, Circle(0.04)));
                o.Add(new PlanItem("symbol", false, [P(0.028, 0.028), P(0.1, 0.1)]));
                o.Add(new PlanItem("symbol", false, [P(0.1, 0.1), P(0.14, 0.07)]));
                o.Add(new PlanItem("symbol", false, [P(-0.04, -0.04), P(0.04, 0.04)]));
                break;
            case "downlight":
                o.Add(new PlanItem("symbol", true, Circle(0.05)));
                o.Add(new PlanItem("heavy", true, Circle(0.02)));
                break;
            case "linear":
                o.Add(new PlanItem("symbol", true, [P(-0.15, -0.03), P(0.15, -0.03), P(0.15, 0.03), P(-0.15, 0.03)]));
                o.Add(new PlanItem("symbol", false, [P(-0.15, 0), P(0.15, 0)]));
                break;
            case "wallLight":
                o.Add(new PlanItem("symbol", true, Circle(0.05)));
                o.Add(new PlanItem("symbol", false, [P(-0.035, -0.035), P(0.035, 0.035)]));
                o.Add(new PlanItem("symbol", false, [P(-0.035, 0.035), P(0.035, -0.035)]));
                o.Add(new PlanItem("symbol", false, [P(-0.07, 0.065), P(0.07, 0.065)]));
                break;
            case "fan":
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d))));
                o.Add(new PlanItem("symbol", true, [P(-0.05, -0.06), P(0.08, 0), P(-0.05, 0.06)]));
                break;
            case "diffuser":
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, -d), P(w, d)]));
                o.Add(new PlanItem("symbol", false, [P(-w, d), P(w, -d)]));
                break;
            // An air terminal on a wall (GitHub #194): its body's outline against the face, and an arrow the way the air goes,
            // out into the room from a supply register, in to the wall at an extract grille. Its back is local +y (the wall).
            case "diffuserWall":
            case "grilleWall":
            {
                o.Add(new PlanItem("symbol", true, box));
                const double reach = 0.25, head = 0.07;
                o.Add(new PlanItem("symbol", false, [P(0, -d), P(0, -d - reach)]));
                var tip = code == "diffuserWall" ? -d - reach : -d;
                var back = code == "diffuserWall" ? head : -head;
                o.Add(new PlanItem("symbol", false, [P(-head * 0.7, tip + back), P(0, tip), P(head * 0.7, tip + back)]));
                break;
            }
            case "stack":
                o.Add(new PlanItem("heavy", true, Circle(0.055)));
                break;
            case "cap":
                o.Add(new PlanItem("heavy", false, [P(0, -0.04), P(0, 0.04)]));
                break;
            case "coupling":
                // Two strokes across the run, either side of the joint.
                o.Add(new PlanItem("symbol", false, [P(-w, -d), P(-w, d)]));
                o.Add(new PlanItem("symbol", false, [P(w, -d), P(w, d)]));
                break;
            case "meterBox":
                // The box on the facade, its door's diagonal, the service coming up into it.
                o.Add(new PlanItem("heavy", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, d), P(w, -d)]));
                break;
            case "regulator":
                // A valve with the regulator's spring dome over it.
                o.Add(new PlanItem("symbol", true, [P(-w, -d), P(w, d), P(w, -d), P(-w, d)]));
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d) * 0.6)));
                break;
            case "gasMeter":
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, -d), P(w, d)]));
                o.Add(new PlanItem("symbol", false, [P(-w, d), P(w, -d)]));
                break;
            case "gasCock":
                // ISO 4067's valve, its body filled for gas, a handle across.
                o.Add(new PlanItem("heavy", true, [P(-w, -d), P(w, d), P(w, -d), P(-w, d)]));
                o.Add(new PlanItem("symbol", false, [P(0, 0), P(0, d * 1.8)]));
                break;
            case "flex":
            {
                // A wavy line between its ends.
                var wave = new List<Vec2>();
                for (var k = 0; k <= 10; k++) wave.Add(P(-w + 2 * w * k / 10, k % 2 == 0 ? 0 : (k % 4 == 1 ? 0.025 : -0.025)));
                o.Add(new PlanItem("symbol", false, wave));
                break;
            }
            case "cooker":
                o.Add(new PlanItem("symbol", true, box));
                foreach (var (cx, cy) in new[] { (-0.5, -0.5), (0.5, -0.5), (-0.5, 0.5), (0.5, 0.5) })
                    o.Add(new PlanItem("symbol", true, [.. Chords.Ring(new Vec2(cx * w, cy * d), 0.08).Select(q => P(q.X, q.Y))]));
                break;
            case "waterHeater":
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d) * 0.6)));
                break;
            case "tappingTee":
                o.Add(new PlanItem("heavy", true, Circle(0.07)));
                o.Add(new PlanItem("symbol", false, [P(-w, 0), P(w, 0)]));
                break;
            case "oilTank":
                // The tank's outline and its level line.
                o.Add(new PlanItem("heavy", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, -d * 0.4), P(w, -d * 0.4)]));
                break;
            case "oilFilter":
                o.Add(new PlanItem("symbol", true, [P(-w, 0), P(0, d), P(w, 0), P(0, -d)]));
                o.Add(new PlanItem("symbol", false, [P(0, -d), P(0, d)]));
                break;
            case "fillPoint":
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d))));
                o.Add(new PlanItem("symbol", true, [P(-w * 0.6, -d * 0.4), P(w * 0.6, -d * 0.4), P(0, d * 0.6)]));
                break;
            case "ventCap":
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d))));
                o.Add(new PlanItem("symbol", false, [P(-w, w), P(w, -w)]));
                break;
            // Fire protection (report #89): symbols drawn larger than the small devices they stand for, so the plan reads.
            case "firePanel":
                o.Add(new PlanItem("heavy", true, box));
                o.Add(new PlanItem("symbol", true, [P(-w * 0.6, -d * 0.5), P(w * 0.6, -d * 0.5), P(w * 0.6, d * 0.5), P(-w * 0.6, d * 0.5)]));
                o.Add(new PlanItem("symbol", false, [P(-w * 0.6, -d * 0.5), P(w * 0.6, d * 0.5)]));
                break;
            case "smokeDetector":
                o.Add(new PlanItem("symbol", true, Circle(0.15)));
                o.Add(new PlanItem("symbol", true, Circle(0.08)));
                o.Add(new PlanItem("heavy", true, Circle(0.025)));
                break;
            case "heatDetector":
                o.Add(new PlanItem("symbol", true, Circle(0.15)));
                o.Add(new PlanItem("symbol", false, [P(0, -0.03), P(0, 0.1)]));
                o.Add(new PlanItem("heavy", true, Enumerable.Range(0, 10).Select(k => P(0.035 * Math.Cos(2 * Math.PI * k / 10), -0.06 + 0.035 * Math.Sin(2 * Math.PI * k / 10))).ToList()));
                break;
            case "callPoint":
                // A square with a dot: the manual call point.
                o.Add(new PlanItem("symbol", true, [P(-0.1, -0.1), P(0.1, -0.1), P(0.1, 0.1), P(-0.1, 0.1)]));
                o.Add(new PlanItem("heavy", true, Circle(0.035)));
                break;
            case "sounder":
            case "sounderBeacon":
                // A horn: its body and its flare; a beacon's rays over it.
                o.Add(new PlanItem("symbol", true, [P(-0.12, -0.05), P(-0.04, -0.05), P(0.1, -0.13), P(0.1, 0.13), P(-0.04, 0.05), P(-0.12, 0.05)]));
                if (code == "sounderBeacon")
                    foreach (var a in new[] { -0.6, 0.0, 0.6 }) o.Add(new PlanItem("symbol", false, [P(0.14 * Math.Cos(a), 0.14 * Math.Sin(a)), P(0.2 * Math.Cos(a), 0.2 * Math.Sin(a))]));
                break;
            case "fireTank":
                o.Add(new PlanItem("heavy", true, box));
                o.Add(new PlanItem("symbol", false, [P(-w, -d * 0.4), P(w, -d * 0.4)]));
                o.Add(new PlanItem("symbol", false, [P(-w * 0.2, d * 0.1), P(w * 0.2, d * 0.1)]));
                break;
            case "firePump":
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("symbol", true, Circle(Math.Min(w, d) * 0.7)));
                o.Add(new PlanItem("heavy", true, [P(-Math.Min(w, d) * 0.4, -Math.Min(w, d) * 0.5), P(Math.Min(w, d) * 0.7, 0), P(-Math.Min(w, d) * 0.4, Math.Min(w, d) * 0.5)]));
                break;
            case "hydrant":
                // The cabinet and its hose reel.
                o.Add(new PlanItem("heavy", true, box));
                o.Add(new PlanItem("symbol", true, Enumerable.Range(0, 20).Select(k => P(Math.Min(w, d) * 0.7 * Math.Cos(2 * Math.PI * k / 20), Math.Min(w, d) * 0.7 * Math.Sin(2 * Math.PI * k / 20))).ToList()));
                break;
            case "externalHydrant":
                o.Add(new PlanItem("heavy", true, Circle(Math.Min(w, d))));
                o.Add(new PlanItem("symbol", false, [P(-w * 1.4, 0), P(w * 1.4, 0)]));
                break;
            case "breechingInlet":
                // Two inlets meeting in one pipe.
                o.Add(new PlanItem("symbol", true, box));
                o.Add(new PlanItem("heavy", false, [P(-w * 0.7, -d), P(0, d * 0.2), P(w * 0.7, -d)]));
                o.Add(new PlanItem("heavy", false, [P(0, d * 0.2), P(0, d)]));
                break;
            case "sprinkler":
                o.Add(new PlanItem("symbol", true, Circle(0.06)));
                foreach (var a in new[] { 0.25, 0.75, 1.25, 1.75 })
                    o.Add(new PlanItem("symbol", false, [P(0.06 * Math.Cos(a * Math.PI), 0.06 * Math.Sin(a * Math.PI)), P(0.11 * Math.Cos(a * Math.PI), 0.11 * Math.Sin(a * Math.PI))]));
                break;
            default:
                o.Add(new PlanItem("symbol", true, box));
                break;
        }
        return o;
    }

    /// <summary>
    /// A symbol definition's drawing (a symbol of the user's own, Drafting → Save as symbol) as plan items: its insertion point
    /// on the node's point, its +x along the node's X; its mm on paper as at 1:50 (an annotation symbol) or the building's (a
    /// model one). Strokes as lines (a pen of 0.45 mm or more as the heavy line), fills, texts; hatches are left out.
    /// </summary>
    internal static List<PlanItem> DefItems(IModelView m, SymbolDef def, bool paper, Func<double, double, Vec2> P, double angleDeg)
    {
        var unit = paper ? SymbolScale / 1000 : 0.001;
        var sd = SymbolRender.Render(m, def, Symbols.Resolver(m, def, null, null), unit);
        var o = new List<PlanItem>();
        Vec2 Q(Vec2 q) => P(q.X * unit, q.Y * unit);
        foreach (var st in sd.Strokes)
            if (st.Pts.Count >= 2) o.Add(new PlanItem(st.Width >= 0.45 ? "heavy" : "symbol", st.Closed, [.. st.Pts.Select(Q)]));
        foreach (var f in sd.Fills)
            foreach (var loop in f.Loops)
                if (loop.Count >= 3) o.Add(new PlanItem("fill", true, [.. loop.Select(Q)]));
        foreach (var t in sd.Texts)
            if (t.Text.Length > 0) o.Add(new PlanItem("text", false, [Q(t.At)]) { Text = t.Text, TextHeight = t.Height * unit, TextAngle = t.Angle + angleDeg });
        return o;
    }

    /// <summary>The scale (1 : n) the coded symbols are drawn at in metres: a plan at another scale draws those sized on paper that much larger or smaller.</summary>
    public const double SymbolScale = 50;

    /// <summary>Whether a role's symbol is sized on paper in the project's set (Lapin's ISO set: all but the bodies' real outlines, appliances, fixtures, tanks).</summary>
    public static bool PaperSized(IModelView m, Role role) => MepSymbols.For(m, role.Id).Paper;

    /// <summary>A colour paled towards white (a coverage circle's, under the plan's lines).</summary>
    public static string Pale(string color, double by = 0.65)
    {
        if (color.Length != 7 || color[0] != '#' || !int.TryParse(color.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out var rgb)) return "#c8c8c8";
        int Mix(int c) => (int)Math.Round(c + (255 - c) * by);
        return $"#{Mix((rgb >> 16) & 255):x2}{Mix((rgb >> 8) & 255):x2}{Mix(rgb & 255):x2}";
    }

    public static IEnumerable<QuantitySet> Quantities(Entity e, ElementGeometry? g, IModelView m)
    {
        var role = RoleOf(e);
        if (role == null) yield break;
        var list = new List<Quantity> { new("Count", 1, "COUNT") };
        if (role.Duty > 0 || e.NumOrNull("duty") != null) list.Add(new("Duty", e.NumOrNull("duty") ?? role.Duty, "COUNT", role.DutyUnit));
        if (Consumption(e, role) is > 0 and var c) list.Add(new("Consumption", c, "COUNT", role.EndpointFor == Services.FuelOil || role.Ports.Any(p => p.Service == Services.FuelOil) ? "L/h" : "m³/h"));
        if (role.IsRise) list.Add(new("Length", Math.Abs(RiseTop(m, e) - (StoreyZ(m, e) + Elevation(e, role))), "LENGTH"));
        yield return new QuantitySet("Lapin_Mep", list);
    }

    /// <summary>
    /// What a device covers, a radius in metres: the node's own <c>coverage</c>; a hydrant's hose and compact jet (its own or
    /// its role's); else its role's (a detector's planning radius). 0: nothing drawn.
    /// </summary>
    public static double Coverage(Entity e, Role role)
    {
        if (e.NumOrNull("coverage") is { } own) return Math.Max(0, own);
        if (role.HoseLength > 0) return Math.Max(0, (e.NumOrNull("hoseLength") ?? role.HoseLength) + (e.NumOrNull("jetLength") ?? role.JetLength));
        return role.Coverage;
    }

    /// <summary>A gas or fuel oil appliance's consumption: its own, else its role's (0 for what burns nothing).</summary>
    public static double Consumption(Entity e, Role role) => e.NumOrNull("consumption") ?? role.Consumption;

    /// <summary>A gas appliance's type by its flue (A, B, C): its own, else its role's.</summary>
    public static string? Flue(Entity e, Role role) => e.Str("flue") is "A" or "B" or "C" ? e.Str("flue") : role.Flue;

    /// <summary>A node placed: on the storey, in the system, with the role's defaults and what the command gives over them.</summary>
    public static Entity Place(ICommandContext ctx, Entity system, Role role, string storeyId, JsonObject a)
    {
        var service = Systems.Service(system);
        if (!role.Ports.Any(p => Roles.Takes(p, service))) throw new CommandException($"A {role.Label.ToLowerInvariant()} has no port for {Services.Label(service).ToLowerInvariant()}.");
        var attrs = new JsonObject
        {
            ["role"] = role.Id, ["systemId"] = system.Id,
            ["x"] = Json.Number(a["x"]) ?? throw new CommandException("Where? (x, y)"), ["y"] = Json.Number(a["y"]) ?? throw new CommandException("Where? (x, y)"),
            ["rotation"] = Json.Number(a["rotation"]) ?? 0,
        };
        foreach (var k in new[] { "elevation", "width", "depth", "height", "duty", "toElevation", "consumption", "capacity", "coverage", "hoseLength", "jetLength", Frames.ModulesKey }) if (Json.Number(a[k]) is { } v) attrs[k] = v;
        if ((string?)a["flue"] is "A" or "B" or "C") attrs["flue"] = (string)a["flue"]!;
        if ((string?)a["placement"] is "indoor" or "outdoor" or "buried") attrs["placement"] = (string)a["placement"]!;
        // An air terminal on a wall or a floor (GitHub #194): its body, ports, symbol and predefined type follow; on a floor, unhosted, its top flush with the storey.
        var mounting = TerminalMounting.Takes(role) && (string?)a[TerminalMounting.Key] is TerminalMounting.Wall or TerminalMounting.Floor ? (string)a[TerminalMounting.Key]! : null;
        if (mounting != null) attrs[TerminalMounting.Key] = mounting;
        if (mounting == TerminalMounting.Floor && attrs["elevation"] == null) attrs["elevation"] = -(Json.Number(a["height"]) ?? role.Size.Z);
        // A buried tank lies under the ground, its top 0.6 m down, unless an elevation is given.
        if ((string?)attrs["placement"] == "buried" && attrs["elevation"] == null) attrs["elevation"] = -(Json.Number(a["height"]) ?? role.Size.Z) - 0.6;
        if (role.ObjectType != null) attrs["objectType"] = role.ObjectType;
        // A light placed lights (docs/plan-render.md, S2): 1000 lm at 3500 K from under its body; those placed before stay dark until given data.
        if (role.IfcClass == "IfcLightFixture") attrs[Platform.Lighting.Lights.Key] = Platform.Lighting.LightSpec.Default.ToJson();
        if ((string?)a["toStoreyId"] is { } to) attrs["toStoreyId"] = Spatial.Require(ctx.Model, to, IfcClass.BuildingStorey).Id;
        if ((string?)a["name"] is { Length: > 0 } nm) attrs["name"] = nm;
        var count = Of(ctx.Model, system.Id).Count(n => n.Str("role") == role.Id) + 1;
        var node = new Entity(ctx.NewId(), role.IfcClass, (string?)a["name"] is { Length: > 0 } name ? name : $"{role.Label} {count}", attrs, TerminalMounting.Predefined(role, mounting));
        ctx.Add(node);
        Spatial.Contain(ctx, storeyId, node.Id);
        return node;
    }

    /// <summary>The fields every node shows (the module registers the classes: a class may hold nodes and runs both).</summary>
    public static readonly FieldDescriptor[] Fields =
    [
        new("role", "Role", "choice", Choices: [.. Roles.All.Select(x => x.Id)], ReadOnly: true),
        new("x", "X", "length"), new("y", "Y", "length"), new("rotation", "Rotation", "number", Min: -360, Max: 360),
        new("elevation", "Elevation", "length"), new("width", "Width", "length", Min: 0.01), new("depth", "Depth", "length", Min: 0.01), new("height", "Height", "length", Min: 0.01),
        new("duty", "Duty", "number", Min: 0), new("toElevation", "Goes to (elevation)", "length"),
        new("consumption", "Consumption", "number", Min: 0), new("flue", "Appliance type (flue)", "choice", Choices: ["A", "B", "C"]),
        new("placement", "Placement", "choice", Choices: ["indoor", "outdoor", "buried"]), new("capacity", "Capacity (L)", "number", Min: 0),
        new("coverage", "Coverage radius", "length", Min: 0), new("hoseLength", "Hose length", "length", Min: 0), new("jetLength", "Compact jet", "length", Min: 0),
        // An air terminal's mounting (GitHub #194): ceiling, wall (a sidewall register or grille) or floor.
        new(TerminalMounting.Key, "Mounted on", "choice", Choices: TerminalMounting.Values),
        // A mounting box's modules, or the modules a device takes in its box (decision 3255).
        new(Frames.ModulesKey, "Modules", "number", Min: 1, Max: 48),
        // A hosted device's host and where it is on it (decision 1500).
        .. HostedDevices.Fields,
    ];

    public static string Label(string cls) => Roles.All.First(x => x.IfcClass == cls).Label;
}

/// <summary>
/// Nodes and runs move, turn and mirror in plan as any element; a node's
/// connected runs follow it, and their points are written where they are
/// drawn (<see cref="Runs.Refollow"/>), so their handles stay on them. Runs
/// carried by the same transformation move by themselves.
/// </summary>
sealed class MepPlacement : IElementPlacement, IElementUpdate
{
    public bool Handles(Entity e) => Nodes.IsNode(e) || Runs.IsRun(e);

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving)
    {
        var attrs = e.CloneAttrs();
        if (Nodes.IsNode(e))
        {
            var p = t.Point(Nodes.Position(e));
            attrs["x"] = p.X; attrs["y"] = p.Y;
            attrs["rotation"] = t.Angle(Nodes.Rotation(e)) * 180 / Math.PI;
            ctx.Replace(e.With(attrs: attrs));
            Runs.RefollowOn(ctx, e.Id, moving);
            return;
        }
        attrs["points"] = Runs.J(Runs.Points(e).Select(t.Point).ToList());
        ctx.Replace(e.With(attrs: attrs));
        // Its ends on what stays: followed (an end on what moves with it moves by itself); the branches off it that stay follow it.
        var onMoving = new[] { "start", "end" }.Any(end => Runs.EndOf(ctx.Model, e, end) is { } x && moving.Contains(x.NodeId ?? x.RunId ?? ""));
        if (!onMoving) Runs.Refollow(ctx, e.Id, moving);
        else foreach (var (branch, _) in Runs.BranchesOf(ctx.Model, e.Id).ToList()) if (!moving.Contains(branch.Id)) Runs.Refollow(ctx, branch.Id, moving);
    }

    public void Updated(ICommandContext ctx, Entity before, Entity after)
    {
        if (Nodes.IsNode(after))
        {
            // An air terminal's mounting changed: turned, and put on a host of that kind where it is (GitHub #194).
            if (TerminalMounting.Of(after) is { } now && now != TerminalMounting.Of(before)) TerminalMounting.Remount(ctx, before, after);
            // Resized: its own ports move with its body, as its type's and role's do (forum topic 451).
            else if (Nodes.RoleOf(after) is { } role && !TerminalMounting.Takes(role))
                NodePorts.RescaleOwn(ctx, after, Nodes.Size(ctx.Model, before, role), Nodes.Size(ctx.Model, after, role));
            Runs.RefollowOn(ctx, after.Id);
        }
        else if (Runs.IsRun(after)) Runs.Refollow(ctx, after.Id);
    }
}
