using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Mep;

/// <summary>
/// MEP: the building's services as systems drawn as schematics on the plan
/// (docs/plan-mep.md, decision 133). A system holds the defaults; nodes
/// (sources, endpoints, fittings, rises) have ports; runs join them, their
/// parts generated; connections are port relationships that hold when things
/// move; a system is placed whole from a template and grows by endpoints that
/// join it. Commands are "mep.…". The engineering on the network (sizing,
/// checks, the assistants, the laying rules by material) is mep-pro's, which
/// hooks in through <see cref="MepHooks"/>.
/// </summary>
public sealed class MepModule : ILapinModule
{
    public string Id => "mep";
    public string Name => "MEP";

    public void Register(IModuleRegistry r)
    {
        Systems.Register(r);
        Runs.Register(r);
        // Ducts, pipes and cables a file brought as references made native runs (in-app idea #301, decisions 3330–3335).
        RunConversion.Register(r);
        // Each class once: a class may hold nodes (a stack is an IfcPipeSegment) and runs; the entity's attributes say which.
        foreach (var cls in Nodes.Classes.Union(Runs.Classes))
        {
            var isNode = Nodes.Classes.Contains(cls);
            var isRun = Runs.Classes.Contains(cls);
            var fields = (isNode ? Nodes.Fields : []).Concat(isRun ? Runs.Fields : []).GroupBy(f => f.Key).Select(g => g.First()).ToList();
            r.Class(new(cls, isRun ? Runs.Label(cls) : Nodes.Label(cls), fields, isRun ? "#c0392b" : "#8a8f98"));
            r.Geometry(cls, (e, m, services) => Runs.IsRun(e) ? Runs.Geometry(e, m) : Nodes.IsNode(e) ? Nodes.Geometry(e, m, services) : null);
            r.Quantities(cls, (e, g, m) => Runs.IsRun(e) ? Runs.Quantities(e, g, m) : Nodes.Quantities(e, g, m));
        }
        // Hosted devices (forum topic 329, decisions 1500–1507): kept on their wall, ceiling or floor, a flush box's recess, switch legs.
        var hosted = new HostedDeviceFollowers();
        r.Service<ICommandFollowUp>(hosted);
        r.Service<IDeletionFollowers>(hosted);
        r.Service<ISplitFollower>(hosted);
        r.Service<ITransformFollowers>(hosted);
        r.Service<IElementRise>(hosted);
        r.Service<IHostedKind>(new DeviceHostKind());
        r.Service<Lapin.Platform.Coordination.IProvisionOpenings>(new DeviceRecesses());
        SwitchLegs.Register(r);
        // Frames first (forum topic 451, decisions 3255–3257): mounting boxes with the devices in them, kept in them; after the hosted
        // devices' follow-up, so a box settled on its moved wall carries its devices in the same step.
        Frames.Register(r);
        // The electrical calculation in the open module (decisions 3254, 3258–3260): loads, currents, voltage drop, the check.
        ElectricalModule.Register(r);
        PlumbingModule.Register(r);
        VentilationModule.Register(r);
        HeatingModule.Register(r);
        DeviceTypes.Register(r);
        // Ports of the user's own on a node or its type, placed anywhere on its body (decisions 2325–2326).
        NodePorts.Register(r);
        DeviceLayouts.Register(r);
        RegisterDevices(r);
        var placement = new MepPlacement();
        r.Service<IElementPlacement>(placement);
        r.Service<IElementUpdate>(placement);
        RegisterLayout(r);
        r.Service<IIfcNetwork>(new MepNetwork());
        // The IFC class, predefined type and object type of nodes, runs, carriers and their types, as the user chooses (forum topic 451, Mike's point 1).
        r.Service<IIfcReclassable>(new MepIfcClasses());
        // Split, Trim/Extend and Offset on runs (audit §15).
        r.Service<IPolylinePieces>(new RunPieces());
        // Runs in the cut order (decision 293): over walls (50), roofs (55) and floors (60), under beams, columns and footings;
        // they cut no envelope of their own but provision openings, worked out from the run (MepProvisions).
        foreach (var cls in Runs.Classes) r.Cutter(cls, 70, null);
        r.Service<Lapin.Platform.Coordination.IProvisionOpenings>(new MepProvisions());
        r.Service<IScheduleSource>(new MepEquipmentSchedule());
        MepEquipmentSchedule.RegisterTemplate(r);
        r.Service<IScheduleSource>(new MepRunSchedule());
        r.Service<IScheduleSource>(new GasSchedule());
        r.Service<IScheduleSource>(new FireSchedule());
        GasSupply.Register(r);
        // Cable trays, ladders, trunking and conduit (report #147): carriers drawn as runs are, cables laid in them.
        CableCarriers.Register(r);
        // Exhaust fans and ventilators (report #55): their own elements and types, a wall fan's provision, a duct to an outlet.
        Fans.ExhaustFans.Register(r);
        // Tags of runs, rises and terminals (their fields, tag types and Tag system); coverage circles drawn by the view's setting.
        MepTags.RegisterFields(Nodes.Classes.Union(Runs.Classes));
        MepTags.Register(r);
        r.Service<IPlanInView>(new MepPlanInView());
        // The plan symbols' sets: Lapin's ISO 4067 / IEC 60617 set (data), the pending Romanian STAS one, the project's own of drawn symbols.
        MepSymbols.Register(r);
        // A legend of the symbols and line types a view (or a sheet's views) draws, on a sheet or a view.
        r.Service<ILegendKind>(new MepLegend());
        // On the plan the schematic is drawn from symbols, not from the bodies' cut.
        foreach (var cls in Nodes.Classes.Concat(Runs.Classes)) Generator.SymbolicInPlan.Add(cls);
        r.Catalog("roles", new JsonArray(Roles.All.Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Id, ["label"] = x.Label, ["ifcClass"] = x.IfcClass, ["kind"] = x.Kind, ["symbol"] = x.Symbol,
            ["services"] = new JsonArray(x.Ports.Select(p => p.Service).Distinct().Select(s => (JsonNode)s).ToArray()),
            ["ports"] = new JsonArray(x.Ports.Select(p => (JsonNode)new JsonObject { ["key"] = p.Key, ["service"] = p.Service, ["flow"] = p.Flow.ToString().ToLowerInvariant(), ["pair"] = p.Pair, ["many"] = p.Many,
                ["at"] = new JsonArray(p.At.X, p.At.Y, p.At.Z), ["dir"] = new JsonArray(p.Dir.X, p.Dir.Y, p.Dir.Z), ["size"] = p.Size }).ToArray()),
            ["size"] = new JsonArray(x.Size.X, x.Size.Y, x.Size.Z), ["elevation"] = x.Elevation, ["duty"] = x.Duty, ["dutyUnit"] = x.DutyUnit,
            ["endpointFor"] = x.EndpointFor, ["consumption"] = x.Consumption, ["flue"] = x.Flue,
            ["chain"] = x.Chain, ["coverage"] = x.Coverage, ["hoseLength"] = x.HoseLength, ["jetLength"] = x.JetLength,
        }).ToArray()));
        r.Catalog("services", new JsonArray(Services.All.Select(s => (JsonNode)new JsonObject { ["id"] = s, ["label"] = Services.Label(s), ["defaults"] = SystemDefaults.For(s).ToJson(), ["style"] = SystemStyle.For(s).ToJson() }).ToArray()));
        r.Catalog("materials", new JsonArray(RunMaterials.All.Select(x => (JsonNode)new JsonObject
        {
            ["id"] = x.Id, ["label"] = x.Label, ["services"] = new JsonArray(x.Services.Select(s => (JsonNode)s).ToArray()),
            ["aliases"] = new JsonArray((x.Aliases ?? []).Select(s => (JsonNode)s).ToArray()),
        }).ToArray()));

        // A node placed on a storey, in a system; dropped on a run, it splits it and takes both halves.
        r.Command("placeNode", "Place", (ctx, a) =>
        {
            var system = Systems.Require(ctx.Model, (string?)a["systemId"]);
            // A node of a type (a custom node, decision 2324): the type's role, its body, its ports.
            var type = (string?)a["typeId"] is { } tid ? ctx.Model.Get(tid) is { Class: DeviceTypes.Class } t ? t : throw new CommandException("There is no such device type.") : null;
            var role = type != null ? DeviceTypes.RoleOfSpec(type.Attrs["spec"] as JsonObject) ?? throw new CommandException($"„{type.Name}” names no role.") : Roles.Require((string?)a["role"]);
            var storey = (string?)a["storeyId"] is { } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey) : Spatial.Storeys(ctx.Model).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
            if (type != null && a["name"] == null) { a = (JsonObject)a.DeepClone(); a["name"] = $"{type.Name} {Nodes.All(ctx.Model).Count(n => DeviceTypes.TypeOf(ctx.Model, n)?.Id == type.Id) + 1}"; }
            var node = Nodes.Place(ctx, system, role, storey.Id, a);
            if (type != null) ctx.Relate(IfcClass.RelDefinesByType, type.Id, node.Id);
            // An endpoint placed with connect: joined to the system's network by a run of its own.
            if (a["connect"] is JsonValue cv && cv.TryGetValue<bool>(out var connect) && connect && role.KindIn(Systems.Service(system)) == "endpoint" && (string?)a["onRunId"] == null)
            {
                var joined = Layout.Connect(ctx, ctx.Model.Get(system.Id)!, ctx.Model.Get(node.Id)!);
                return new JsonObject { ["id"] = node.Id, ["runId"] = joined?.Id };
            }
            if ((string?)a["onRunId"] is { } rid)
            {
                var run = ctx.Model.Get(rid) ?? throw new CommandException("There is no such run.");
                if (!Runs.IsRun(run)) throw new CommandException("Not a run.");
                if (!role.IsInline) throw new CommandException($"A {role.Label.ToLowerInvariant()} does not sit on a run.");
                Runs.SplitAt(ctx, run, ctx.Model.Get(node.Id)!);
            }
            return new JsonObject { ["id"] = node.Id };
        });

        // The network of a system (or of all): nodes with their ports and what is on them, runs with their ends.
        r.Query("network", (q, a) =>
        {
            var m = q.Model;
            var systems = (string?)a["systemId"] is { } sid ? [Systems.Require(m, sid)] : Systems.All(m).ToList();
            return new JsonArray(systems.Select(s => (JsonNode)new JsonObject
            {
                ["id"] = s.Id, ["name"] = s.Name, ["service"] = Systems.Service(s), ["defaults"] = Systems.Of(s).ToJson(),
                ["nodes"] = new JsonArray(Nodes.Of(m, s.Id).Select(n => (JsonNode)new JsonObject
                {
                    ["id"] = n.Id, ["name"] = n.Name, ["role"] = n.Str("role"), ["storeyId"] = Spatial.StoreyOf(m, n.Id)?.Id,
                    // The user's own properties, by set (decision 2323): what a plugin reads for loads and bills of materials.
                    ["typeId"] = DeviceTypes.TypeOf(m, n)?.Id, ["properties"] = Properties(m, n),
                    ["ports"] = new JsonArray(Nodes.Ports(m, n).Select(p => (JsonNode)new JsonObject
                    {
                        ["key"] = p.Port.Key, ["service"] = p.Port.Service, ["flow"] = p.Port.Flow.ToString().ToLowerInvariant(),
                        ["at"] = new JsonArray(p.At.X, p.At.Y, p.At.Z), ["taken"] = Runs.PortTaken(m, n, p.Port.Key),
                        // A port that takes several runs (an electrical box's) and the runs on it (decision 2320).
                        ["many"] = p.Port.Many, ["pair"] = p.Port.Pair, ["source"] = NodePorts.Sources(m, n).GetValueOrDefault(p.Port.Key, "role"), ["size"] = p.Port.Size,
                        ["local"] = new JsonArray(p.Port.At.X, p.Port.At.Y, p.Port.At.Z), ["dir"] = new JsonArray(p.Port.Dir.X, p.Port.Dir.Y, p.Port.Dir.Z), ["runs"] = new JsonArray([.. Runs.RunsOnPort(m, n, p.Port.Key).Select(x => x.Run.Id).Distinct().Select(x => (JsonNode)x)]),
                    }).ToArray()),
                }).ToArray()),
                ["runs"] = new JsonArray(Runs.Of(m, s.Id).Select(r2 => (JsonNode)new JsonObject
                {
                    ["id"] = r2.Id, ["name"] = r2.Name, ["storeyId"] = Spatial.StoreyOf(m, r2.Id)?.Id, ["points"] = Runs.J(Runs.Points(r2)),
                    ["start"] = End(Runs.EndOf(m, r2, "start")), ["end"] = End(Runs.EndOf(m, r2, "end")),
                }).ToArray()),
            }).ToArray());
        });

        // What is left open: every port of the system's nodes with no run on it (a pair counts as one), and every run end on nothing.
        r.Query("openPorts", (q, a) =>
        {
            var m = q.Model;
            var systems = (string?)a["systemId"] is { } sid ? [Systems.Require(m, sid)] : Systems.All(m).ToList();
            var o = new JsonArray();
            foreach (var s in systems)
            {
                var service = Systems.Service(s);
                foreach (var n in Nodes.Of(m, s.Id))
                {
                    // A device in a mounting box is reached through the box: its own ports are not open ends.
                    if (Frames.IsNested(m, n)) continue;
                    var seen = new HashSet<string>();
                    foreach (var p in Nodes.Ports(m, n))
                    {
                        if (!Roles.Takes(p.Port, service) || seen.Contains(p.Port.Key)) continue;
                        if (p.Port.Pair != null) seen.Add(p.Port.Pair);
                        if (!Runs.PortTaken(m, n, p.Port.Key)) o.Add((JsonNode)new JsonObject { ["kind"] = "port", ["id"] = n.Id, ["name"] = n.Name, ["port"] = p.Port.Key, ["at"] = new JsonArray(p.At.X, p.At.Y, p.At.Z) });
                    }
                }
                foreach (var r2 in Runs.Of(m, s.Id))
                    foreach (var end in new[] { "start", "end" })
                        if (Runs.EndOf(m, r2, end) == null)
                        {
                            var pts = Runs.Points(r2);
                            var p = pts.Count == 0 ? default : end == "start" ? pts[0] : pts[^1];
                            o.Add((JsonNode)new JsonObject { ["kind"] = "run", ["id"] = r2.Id, ["name"] = r2.Name, ["end"] = end, ["at"] = new JsonArray(p.X, p.Y) });
                        }
            }
            return o;
        });
    }

    /// <summary>A device put on a host where it is (Pick host): <paramref name="host"/> an id, auto, wall, ceiling or floor.</summary>
    internal static void SetHost(ICommandContext ctx, Entity e, string host, string? face)
    {
        var role = Nodes.RoleOf(e)!;
        var attrs = HostedDevices.Unhosted(e);
        var storeyId = Spatial.StoreyOf(ctx.Model, e.Id)?.Id ?? throw new CommandException("The device stands on no storey.");
        if (!HostedDevices.Host(ctx.Model, attrs, role, storeyId, Nodes.Position(e), host, face, TerminalMounting.Of(e)))
            throw new CommandException($"Nothing to host „{e.Name}” there.");
        var with = e.With(attrs: attrs);
        // An air terminal put on a host of another kind is mounted as that host's face says (GitHub #194), at that mounting's height.
        var side = (string?)attrs[HostedDevices.FaceKey] ?? "left";
        if (TerminalMounting.Of(e) is { } was && TerminalMounting.ForFace(side) is var now && now != was)
        {
            with = TerminalMounting.Turn(with, was, now);
            attrs = with.CloneAttrs();
            attrs[HostedDevices.MountKey] = now == TerminalMounting.Wall ? TerminalMounting.WallMount(ctx.Model, storeyId, Nodes.Position(e), Nodes.Size(ctx.Model, with, role), role)
                : now == TerminalMounting.Floor ? -Nodes.Size(ctx.Model, with, role).Z : 0;
        }
        else if (attrs[HostedDevices.MountKey] == null)
        {
            // At its role's height on the host (a wall device), against it (a ceiling or floor one).
            attrs[HostedDevices.MountKey] = HostedDevices.DefaultMount(role, side);
        }
        with = with.With(attrs: attrs);
        ctx.Replace(with);
        HostedDevices.Settle(ctx, with);
    }

    static void RegisterDevices(IModuleRegistry r)
    {
        // A device placed on its host (decision 1500): {role, storeyId?, x, y, host? (auto | wall | ceiling | floor | none | an id),
        // face?, mount?, mountFrom?, mountAt?, faceOffset?, recess?, recessDepth?, systemId?, name?} → {id, host}. In the system
        // given, else the current one of a service its role takes (made when there is none); it joins no run.
        r.Command("placeDevice", "Place device", (ctx, a) => PlaceDevice(ctx, a));
        // Devices put on a host ({ids, host: an id | auto | wall | ceiling | floor, face?}), each where it is.
        r.Command("setHost", "Pick host", (ctx, a) =>
        {
            foreach (var id in Args.Ids(a))
            {
                var e = ctx.Model.Get(id) is { } x && Nodes.IsNode(x) ? x : throw new CommandException("Only an MEP device takes a host.");
                SetHost(ctx, e, (string?)a["host"] ?? "auto", (string?)a["face"]);
            }
            return null;
        });
        // Devices let go of their hosts, staying where they are.
        r.Command("unhost", "Unhost", (ctx, a) =>
        {
            foreach (var id in Args.Ids(a))
                if (ctx.Model.Get(id) is { } e && HostedDevices.IsHosted(e)) ctx.Replace(e.With(attrs: HostedDevices.Unhosted(e)));
            return null;
        });
        // A wall device turned to the wall's other face, where it is along it.
        r.Command("flipHostFace", "Flip side", (ctx, a) =>
        {
            foreach (var id in Args.Ids(a))
                if (ctx.Model.Get(id) is { } e && HostedDevices.IsHosted(e) && HostedDevices.OnWall(e))
                {
                    var attrs = e.CloneAttrs();
                    attrs[HostedDevices.FaceKey] = e.Str(HostedDevices.FaceKey) == "left" ? "right" : "left";
                    var with = e.With(attrs: attrs);
                    ctx.Replace(with);
                    HostedDevices.Settle(ctx, with);
                }
            return null;
        });
    }

    /// <summary>A device placed on its host (decision 1500): what <c>mep.placeDevice</c> does, the layout helpers too.</summary>
    public static JsonObject PlaceDevice(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        // A device type (decision 1507): its kind says the role; its mounting, the host it goes on by default.
        var type = (string?)a["typeId"] != null || (string?)a["kind"] != null ? DeviceTypes.For(ctx, (string?)a["typeId"], (string?)a["kind"]) : null;
        var typeSpec = type?.Attrs["spec"] as JsonObject;
        var role = type != null ? DeviceTypes.RoleOfSpec(typeSpec) ?? throw new CommandException($"„{type.Name}” names no role.") : Roles.Require((string?)a["role"]);
        // A face clicked in 3D (decision 1530): the host given by its id, its storey the device's, its height from the point's z.
        var hostEntity = (string?)a["host"] is { } hid && m.Get(hid) is { } he ? he : null;
        var storey = (string?)a["storeyId"] is { } sid ? Spatial.Require(m, sid, IfcClass.BuildingStorey)
            : (hostEntity != null && hostEntity.Class != IfcClass.Slab ? Spatial.StoreyOf(m, hostEntity.Id) : null) ?? Spatial.Storeys(m).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
        var p = Args.Point(a, "x", "y");
        Entity system;
        if ((string?)a["systemId"] is { } given) system = Systems.Require(m, given);
        else
        {
            var services = role.Ports.Select(x => x.Service).Where(x => x != "*").Distinct().ToList();
            system = Systems.All(m).FirstOrDefault(s => services.Contains(Systems.Service(s)))
                ?? Systems.Create(ctx, services.FirstOrDefault() ?? Services.Electrical);
        }
        var host = new JsonObject();
        // An air terminal's mounting (GitHub #194) chooses its host as a type's does: on a wall, the wall face within reach.
        var terminal = TerminalMounting.Takes(role);
        var mounting = (string?)typeSpec?["mounting"] ?? (terminal && (string?)a[TerminalMounting.Key] is TerminalMounting.Wall or TerminalMounting.Floor or TerminalMounting.Ceiling ? (string?)a[TerminalMounting.Key] : null);
        var hosted = HostedDevices.Host(m, host, role, storey.Id, p, (string?)a["host"], (string?)a["face"], mounting);
        if (!hosted && (string?)a["host"] is "wall" or "ceiling" or "floor")
            throw new CommandException((string?)a["host"] == "wall" ? "A wall device goes on a wall: click near a wall's face." : $"There is no {(string?)a["host"]} there.");
        var args = new JsonObject { ["x"] = p.X, ["y"] = p.Y, ["rotation"] = Json.Number(a["rotation"]) ?? 0 };
        foreach (var k in new[] { "width", "depth", "height", "duty", "name" }) if (a[k] != null) args[k] = a[k]!.DeepClone();
        // A terminal is mounted as its host's face says (a wall's side: on the wall), else as asked.
        if (terminal) args[TerminalMounting.Key] = hosted ? TerminalMounting.ForFace((string?)host[HostedDevices.FaceKey]) : mounting;
        if (type != null && args["name"] == null) args["name"] = $"{type.Name} {Nodes.All(m).Count(n => DeviceTypes.TypeOf(m, n)?.Id == type.Id) + 1}";
        var node = Nodes.Place(ctx, system, role, storey.Id, args);
        if (type != null) ctx.Relate(IfcClass.RelDefinesByType, type.Id, node.Id);
        var attrs = node.CloneAttrs();
        foreach (var (k, v) in host) attrs[k] = v?.DeepClone();
        if (hosted)
        {
            var face = (string?)attrs[HostedDevices.FaceKey] ?? "left";
            if (Json.Number(a["mount"]) is { } mount) attrs[HostedDevices.MountKey] = mount;
            else if (Json.Number(a["z"]) is { } z && face is "left" or "right")
            {
                // Its centre where the face was clicked, measured from its reference, to 5 mm.
                var size = Nodes.Size(m, ctx.Model.Get(node.Id)!, role);
                var reference = (string?)a["mountFrom"] == "level" || (string?)a["mountFrom"] == null && type != null && DeviceTypes.MountFrom(m, ctx.Model.Get(node.Id)!) == "level"
                    ? storey.Num("elevation") : HostedDevices.FinishedFloor(m, storey.Id, p);
                var height = z - reference - ((string?)a["mountAt"] == "bottom" ? size.Z / 2 : 0);
                attrs[HostedDevices.MountKey] = Math.Round(height / 0.005) * 0.005;
            }
            else if (terminal && face is "left" or "right") attrs[HostedDevices.MountKey] = TerminalMounting.WallMount(m, storey.Id, p, Nodes.Size(m, ctx.Model.Get(node.Id)!, role), role);
            else if (terminal && face == "top") attrs[HostedDevices.MountKey] = -Nodes.Size(m, ctx.Model.Get(node.Id)!, role).Z;
            else if (type == null) attrs[HostedDevices.MountKey] = HostedDevices.DefaultMount(role, face);
            if ((string?)a["mountFrom"] is { } from && HostedDevices.From.Contains(from)) attrs[HostedDevices.FromKey] = from;
            if ((string?)a["mountAt"] is { } at && HostedDevices.At.Contains(at)) attrs[HostedDevices.AtKey] = at;
            if (Json.Number(a["faceOffset"]) is { } off) attrs[HostedDevices.FaceOffsetKey] = off;
            if (a["recess"] is JsonValue rv && rv.TryGetValue<bool>(out var recess) && recess) attrs[HostedDevices.RecessKey] = true;
            if (Json.Number(a["recessDepth"]) is { } rd) attrs[HostedDevices.RecessDepthKey] = rd;
            // A mounting box on a wall (decision 3255) is sunk into it, its front on the face, its recess as deep as it, unless said otherwise.
            if (role.Id == Frames.Role && face is "left" or "right" && !(a["recess"] is JsonValue fr && fr.TryGetValue<bool>(out var flush) && !flush))
            {
                var depth = Nodes.Size(m, ctx.Model.Get(node.Id)!, role).Y;
                attrs[HostedDevices.RecessKey] = true;
                if (Json.Number(a["faceOffset"]) == null) attrs[HostedDevices.FaceOffsetKey] = -depth;
                if (Json.Number(a["recessDepth"]) == null) attrs[HostedDevices.RecessDepthKey] = Math.Round(depth + 0.005, 6);
            }
        }
        var placed = ctx.Model.Get(node.Id)!.With(attrs: attrs);
        ctx.Replace(placed);
        if (hosted) HostedDevices.Settle(ctx, placed);
        return new JsonObject { ["id"] = node.Id, ["host"] = (string?)attrs[HostedDevices.HostKey], ["systemId"] = system.Id, ["typeId"] = type?.Id };
    }

    static void RegisterLayout(IModuleRegistry r)
    {
        // A system placed whole, resolving from the start: its source at the point, an endpoint beside it (or at "to"), the run between them.
        r.Command("placeSystem", "New system", (ctx, a) =>
        {
            var service = (string?)a["service"] ?? Services.Heating;
            var storey = (string?)a["storeyId"] is { } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey) : Spatial.Storeys(ctx.Model).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
            var at = new Vec2(Json.Number(a["x"]) ?? 0, Json.Number(a["y"]) ?? 0);
            Vec2? to = Args.TryPoint(a["to"]);
            var (system, source, endpoint, run) = Layout.PlaceSystem(ctx, service, storey.Id, at, (string?)a["name"], to);
            return new JsonObject { ["id"] = system.Id, ["sourceId"] = source.Id, ["endpointId"] = endpoint.Id, ["runId"] = run?.Id };
        });
        r.Catalog("templates", new JsonArray(Layout.Templates.Select(t => (JsonNode)new JsonObject
        {
            ["service"] = t.Service, ["source"] = t.Source, ["endpoint"] = t.Endpoint, ["endpoints"] = new JsonArray(t.Endpoints.Select(e => (JsonNode)e).ToArray()),
        }).ToArray()));
        // A fire detection loop closed: from its open end back to the panel's return (report #89).
        r.Command("closeLoop", "Close the loop", (ctx, a) =>
        {
            var system = Systems.Require(ctx.Model, (string?)a["systemId"]);
            if (Systems.Service(system) != Services.FireAlarm) throw new CommandException("Only a fire detection system has a loop to close.");
            var run = Layout.CloseLoop(ctx, system) ?? throw new CommandException("The loop has no open end to bring back to a panel whose return is free.");
            return new JsonObject { ["id"] = run.Id };
        });
        // A handle on a run, where a point falls nearest it.
        r.Command("addHandle", "Add handle", (ctx, a) =>
        {
            var run = ctx.Model.Get((string?)a["runId"] ?? "") ?? throw new CommandException("Which run?");
            if (!Runs.IsRun(run)) throw new CommandException("Not a run.");
            Layout.InsertHandle(ctx, run, new Vec2(Json.Number(a["x"]) ?? 0, Json.Number(a["y"]) ?? 0));
            return null;
        });
        // The fittings a system's runs make (bends and tees), counted at the end of an edit.
        r.Query("fittings", (q, a) =>
        {
            var system = Systems.Require(q.Model, (string?)a["systemId"]);
            int bends = 0, tees = 0;
            foreach (var run in Runs.Of(q.Model, system.Id))
            {
                var (b, t) = Layout.FittingsOf(q.Model, run);
                bends += b; tees += t;
            }
            return new JsonObject { ["bends"] = bends, ["tees"] = tees };
        });
    }

    /// <summary>
    /// A node's own properties by set, as the IFC export writes them (decision 2323): its type's (not its instance defaults) under
    /// its own, each formula worked out; the user's own set <c>Lapin_Parameters</c> for those in none. <c>{set: {name: value}}</c>.
    /// </summary>
    public static JsonObject Properties(IModelView m, Entity n)
    {
        var o = new JsonObject();
        var type = m.RelatingOf(n.Id, IfcClass.RelDefinesByType);
        var typeOwn = type == null ? [] : ParamFormulas.Resolved(m, type, null).Where(p => !Params.IsInstanceDefault(p));
        foreach (var p in typeOwn.Concat(ParamFormulas.Resolved(m, n, type)))
        {
            if ((string?)p["name"] is not { } name) continue;
            var set = Params.SetOf(p) ?? StandardPsets.Own;
            if (o[set] is not JsonObject props) o[set] = props = new JsonObject();
            props[name] = p["value"]?.DeepClone();
        }
        return o;
    }

    static JsonNode? End(RunEnd? e) => e == null ? null : e.NodeId != null
        ? new JsonObject { ["nodeId"] = e.NodeId, ["port"] = e.Port }
        : new JsonObject { ["runId"] = e.RunId, ["station"] = e.Station };
}
