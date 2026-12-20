using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis;

/// <summary>
/// Explicit support objects on analysis nodes: placed on a picked node, with a Fixed, Pinned, Roller (Z held; free in X and Y), Roller along X, Roller along Y or Custom preset and six
/// degrees of freedom in global axes, each held, free or a spring (kN/m, kN·m/rad), compression only optional. A placed support
/// overrides the physical support (footing, base, pile, slab, wall) at its node; the physical support stays underneath for its
/// ground springs (Winkler, piles) and is named as overridden.
/// </summary>
public static class NodeSupports
{
    public const string Class = PlacedSupport.Class;
    public const string Color = "#0b7285";
    public static readonly string[] Dofs = ["UX", "UY", "UZ", "RX", "RY", "RZ"];
    public static readonly string[] DofUnits = ["kN/m", "kN/m", "kN/m", "kN·m/rad", "kN·m/rad", "kN·m/rad"];
    public const double MaxStiffness = PlacedSupportSpec.MaxStiffness;
    const double Tolerance = AnalyticalModel.Tolerance;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Node support",
        [
            // Structured attributes are written only by placeSupport/setNodeSupport: element.update stores text as-is,
            // which would leave the entity unreadable and silently drop the support from the analysis and exports.
            new("at", "Anchor", "text", ReadOnly: true),
            new("hostId", "Host element", "ref"),
            new("appliedCondition", "Boundary condition", "text", ReadOnly: true),
        ], Color, Kind: "annotation"));
        r.Geometry(Class, Geometry);
        r.Service<ITransformFollowers>(new Follow());

        // {node? (with nodeAt?: [x, y, z], where the caller read it) | at?: [x, y, z], host?, preset?: fixed | pinned | roller | rollerZ | rollerAlongX | rollerAlongY | custom, dofs?: 6 states, springs?: 6 numbers/null,
        // compressionOnly?: bool, name?}: a support placed on an analysis node, or on a bar's axis between its nodes (host says which
        // element when two pass there): the analysis cuts the bar at it, which stays one element. One undo step.
        r.Command("placeSupport", "Place node support", (ctx, a) =>
        {
            if (!a.ContainsKey("node") && !a.ContainsKey("at")) throw new CommandException("Say the analysis node (node) or the anchor (at: [x, y, z]) to place the support on.");
            var am = AnalyticalModel.Build(ctx.Model, ctx.Services, new AnalyticalOptions());
            var hostArg = (string?)a["host"] is { Length: > 0 } hostGiven ? hostGiven : null;
            ANode? node = null;
            if ((string?)a["node"] is { Length: > 0 } nodeId)
            {
                node = am.Nodes.FirstOrDefault(n => n.Id == nodeId) ?? throw new CommandException($"There is no analysis node „{nodeId}”.");
                // Node ids are ranks by height, y, x: a support cut into a beam renumbers the nodes above it, so the id a caller read earlier
                // may now name another point. A caller that says where it read the node (nodeAt) gets a refusal rather than that other node.
                if (Args.TryPoint3(a["nodeAt"]) is { } readAt && (node.At - readAt).Length > Tolerance + 1e-9)
                    throw new CommandException($"Node {nodeId} is no longer at [{R(readAt.X)}, {R(readAt.Y)}, {R(readAt.Z)}]: the model changed since the nodes were read. Pick the node again.");
            }
            Vec3 anchor;
            string? barId = null, barName = null;
            if (node != null) anchor = node.At;
            else
            {
                anchor = Args.TryPoint3(a["at"]) ?? throw new CommandException("The support's anchor is [x, y, z] (metres).");
                node = am.Nodes.Where(n => (n.At - anchor).Length <= Tolerance + 1e-9).OrderBy(n => (n.At - anchor).Length).FirstOrDefault();
                if (node == null)
                {
                    // No node there: a bar's axis may pass through it, and the analysis will cut the bar at the support.
                    var bars = am.BarsAt(anchor, hostArg);
                    if (bars.Count == 0 && am.EndNodeNear(anchor, hostArg) is { } end)
                        (node, anchor) = (end, end.At); // beside the axis near its end: the end's node, with no piece shorter than the tolerance
                    else if (bars.Count == 0)
                        throw new CommandException(hostArg != null ? "The host element has no bar passing within 1 cm of there, between its nodes: pick a point on its axis or an analysis node."
                            : "There is no analysis node and no bar's axis within 1 cm of there: pick an analysis node or a point on a beam.");
                    else if (bars.Count > 1) throw new CommandException($"More than one bar passes through there ({string.Join(", ", bars.Select(b => b.Name).Distinct().Take(4))}): say which with host.");
                    else (barId, barName, anchor) = bars[0];
                }
            }
            // The host asked for stays the host when the node is one several elements share, if it has a bar or a shell on that node.
            if (node != null && hostArg != null)
            {
                if (!am.Frames.Any(f => f.Source.SourceId == hostArg && (f.I == node || f.J == node)) && !am.Shells.Any(s => s.Source.SourceId == hostArg && s.Nodes.Contains(node)))
                    throw new CommandException($"The host „{ctx.Model.Get(hostArg)?.Name ?? hostArg}” has no bar or shell at node {node.Id}: pick a node it reaches or leave the host out.");
                barId = hostArg;
            }
            var existing = PlacedSupport.All(ctx.Model).ToList();
            if (existing.Any(p => (p.At - anchor).Length <= Tolerance + 1e-9) || (node != null && am.PlacedSupports.Any(p => p.Node == node)))
                throw new CommandException(node != null ? $"There is already a support at node {node.Id}." : $"There is already a support at that point of „{barName}”.");
            if (a.ContainsKey("preset") && a.ContainsKey("dofs")) throw new CommandException("Say a preset or its six degrees of freedom, not both.");
            var preset = a.ContainsKey("dofs") ? null : (string?)a["preset"] ?? "pinned";
            var spec = ParseSpec(a, preset, null);
            var host = barId ?? HostOf(am, node!);
            var name = (string?)a["name"] is { Length: > 0 } given ? given.Trim() : NextName(ctx.Model);
            var attrs = new JsonObject
            {
                ["at"] = new JsonArray(R(anchor.X), R(anchor.Y), R(anchor.Z)),
            };
            if (host != null) attrs["hostId"] = host;
            WriteSpec(attrs, spec);
            var e = new Entity(ctx.NewId(), Class, name, attrs);
            ctx.Add(e);
            // A point between nodes is checked against the analysis that will cut the bar there, so a support never lands detached.
            if (node == null)
            {
                var cut = AnalyticalModel.Build(ctx.Model, ctx.Services, new AnalyticalOptions());
                node = cut.PlacedSupports.FirstOrDefault(p => p.Id == e.Id) is { Node: { } n, Conflict: false } ? n
                    : throw new CommandException($"The bar „{barName}” cannot be cut at that point (its axis there is not one the analysis keeps): pick an analysis node.");
            }
            return new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["node"] = node.Id };
        });

        // {id, preset? | dofs?: 6 states, springs?: 6 numbers | null, compressionOnly?: bool}: change a placed support's six degrees of freedom. One undo step.
        r.Command("setNodeSupport", "Node support", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such placed support.");
            var current = PlacedSupport.Read(e) ?? throw new CommandException("The placed support has no readable degrees of freedom.");
            PlacedSupportSpec spec;
            if (a.ContainsKey("preset"))
            {
                if (a.ContainsKey("dofs")) throw new CommandException("Say a preset or its six degrees of freedom, not both.");
                var preset = (string?)a["preset"] ?? "";
                spec = ParseSpec(a, preset, current.Spec);
            }
            else if (a.ContainsKey("dofs")) spec = ParseSpec(a, null, current.Spec);
            else if (a.ContainsKey("compressionOnly"))
            {
                if (a["compressionOnly"] is not JsonValue cv || !cv.TryGetValue<bool>(out var only)) throw new CommandException("compressionOnly is true or false.");
                spec = new PlacedSupportSpec([.. current.Spec.States], [.. current.Spec.Springs], only);
            }
            else throw new CommandException("Say a preset (fixed, pinned, roller, rollerAlongX, rollerAlongY or custom) or its six degrees of freedom (dofs).");
            var attrs = e.CloneAttrs();
            WriteSpec(attrs, spec);
            ctx.Replace(e.With(attrs: attrs));
            return new JsonObject { ["id"] = e.Id, ["kind"] = spec.Kind };
        });

        // {bars?: bool}: the placed supports with what they resolved to, the derived supports (with their source) and all analysis nodes
        // for picking; with bars, also each bar's axis, where a support may stand between nodes.
        r.Query("supports", (q, a) => SupportsJson(q, a["bars"] is JsonValue bv && bv.TryGetValue<bool>(out var withBars) && withBars));
    }

    /// <summary>
    /// A placed support goes with its host when element.transform moves, turns or mirrors that host in plan: its anchor takes the same
    /// transformation, so it still meets the host's node. A copy leaves it with the original. A raise, a level moved or a host edited
    /// by its grips is not followed: the support stays, and the analysis names it detached if it no longer meets a node of its host.
    /// </summary>
    sealed class Follow : ITransformFollowers
    {
        public object? Before(ICommandContext ctx, IReadOnlySet<string> moving, IReadOnlySet<string> selected) => null;

        public void After(ICommandContext ctx, object? state, Placement2D t, Placement2D plan, IReadOnlySet<string> moving, IReadOnlySet<string> selected, IReadOnlyDictionary<string, string> copies)
        {
            if (copies.Count > 0) return;
            foreach (var support in ctx.Model.OfClass(Class).ToList())
            {
                if (moving.Contains(support.Id) || support.Str("hostId") is not { } host || !moving.Contains(host) || Args.TryPoint3(support.Attrs["at"]) is not { } at) continue;
                var to = plan.Point(at.Xy);
                var attrs = support.CloneAttrs();
                attrs["at"] = new JsonArray(R(to.X), R(to.Y), R(at.Z));
                ctx.Replace(support.With(attrs: attrs));
            }
        }
    }

    static double R(double v) => Math.Round(v, 6);
    static JsonArray V3(Vec3 v) => new(R(v.X), R(v.Y), R(v.Z));

    static string NextName(IModelView m)
    {
        var used = m.Entities.Where(e => e.Class == Class).Select(e => e.Name).ToHashSet();
        for (var n = 1; ; n++) if (!used.Contains($"S{n}")) return $"S{n}";
    }

    static string? HostOf(AnalyticalModel am, ANode n) =>
        am.Frames.Where(f => f.I == n || f.J == n).Select(f => f.Source.SourceId).FirstOrDefault()
        ?? am.Shells.Where(s => s.Nodes.Contains(n)).Select(s => s.Source.SourceId).FirstOrDefault()
        ?? n.Support?.SourceId;

    static PlacedSupportSpec ParseSpec(JsonObject a, string? preset, PlacedSupportSpec? current)
    {
        string[] states;
        double?[]? given = null;
        if (preset != null)
        {
            var p = PlacedSupportSpec.Preset(preset);
            states = p.States;
        }
        else
        {
            if (a["dofs"] is not JsonArray da || da.Count != 6) throw new CommandException("The degrees of freedom are six states [UX, UY, UZ, RX, RY, RZ], each held, free or spring.");
            states = new string[6];
            for (var i = 0; i < 6; i++)
            {
                if (da[i] is not JsonValue sv || !sv.TryGetValue<string>(out var s) || !PlacedSupportSpec.StateNames.Contains(s))
                    throw new CommandException($"Degree of freedom {Dofs[i]} is held, free or spring.");
                states[i] = s;
            }
        }
        if (a["springs"] is { } sn)
        {
            if (sn is not JsonArray sa || sa.Count != 6) throw new CommandException("The springs are six stiffnesses [kx, ky, kz, krx, kry, krz] (kN/m, kN·m/rad) or null where the degree of freedom is not a spring.");
            given = new double?[6];
            for (var i = 0; i < 6; i++)
            {
                if (sa[i] is null) { given[i] = null; continue; }
                if (Json.Number(sa[i]) is not { } v || !double.IsFinite(v) || v <= 0 || v > MaxStiffness)
                    throw new CommandException($"The stiffness of {Dofs[i]} is a number above 0 (kN/m, kN·m/rad).");
                given[i] = v;
            }
        }
        var springs = new double?[6];
        for (var i = 0; i < 6; i++)
        {
            if (states[i] != "spring") continue;
            springs[i] = given?[i] ?? (current != null && current.States[i] == "spring" ? current.Springs[i] : null);
            if (springs[i] is not { } k || k <= 0 || k > MaxStiffness || !double.IsFinite(k))
                throw new CommandException($"Degree of freedom {Dofs[i]} is a spring: give its stiffness (kN/m, kN·m/rad), above 0.");
        }
        var only = current?.CompressionOnly ?? false;
        if (a["compressionOnly"] is { } cn)
        {
            if (cn is not JsonValue cv || !cv.TryGetValue<bool>(out var b)) throw new CommandException("compressionOnly is true or false.");
            only = b;
        }
        return new PlacedSupportSpec(states, springs, only);
    }

    static void WriteSpec(JsonObject attrs, PlacedSupportSpec spec)
    {
        attrs["appliedCondition"] = spec.Condition();
        if (spec.CompressionOnly) attrs["compressionOnly"] = true; else attrs.Remove("compressionOnly");
    }

    static JsonObject SupportsJson(IQueryContext q, bool withBars)
    {
        var am = AnalyticalModel.Build(q.Model, q.Services, new AnalyticalOptions());
        var placed = new JsonArray();
        // A beam's nodes belong to the level it carries (a beam under the first floor's slab has first-floor nodes), but it is drawn in
        // the plan of its own storey: a support along its span, between its ends, shows where the beam is, as the tool's axis snap does.
        var axisStorey = am.Axes().GroupBy(a => a.SourceId).ToDictionary(g => g.Key, g => g.First().StoreyId);
        string? StoreyOf(PlacedSupport p) => p.HostId != null && axisStorey.TryGetValue(p.HostId, out var own) && own != null && am.BarsAt(p.At, p.HostId).Count > 0 ? own : p.Node?.StoreyId;
        foreach (var p in am.PlacedSupports.OrderBy(x => x.Name, StringComparer.Ordinal))
            placed.Add((JsonNode)new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.Name, ["at"] = V3(p.At), ["hostId"] = p.HostId, ["hostName"] = p.HostId != null ? q.Model.Get(p.HostId)?.Name : null,
                ["node"] = p.Node?.Id, ["nodeAt"] = p.Node != null ? V3(p.Node.At) : null, ["storeyId"] = StoreyOf(p), ["detached"] = p.Detached, ["conflict"] = p.Conflict, ["overrides"] = p.Overrides,
                ["kind"] = p.Spec.Kind, ["held"] = p.Spec.Held, ["dofs"] = new JsonArray(p.Spec.States.Select(s => (JsonNode)s).ToArray()),
                ["springs"] = new JsonArray(p.Spec.Springs.Select(x => (JsonNode?)(x is { } v ? JsonValue.Create(v) : null)).ToArray()),
                ["compressionOnly"] = p.Spec.CompressionOnly,
            });
        var derived = new JsonArray();
        foreach (var n in am.Nodes.Where(n => n.Restraints != null && n.Placed == null))
            derived.Add((JsonNode)new JsonObject
            {
                ["node"] = n.Id, ["at"] = V3(n.At), ["storeyId"] = n.StoreyId, ["kind"] = n.RestraintKind ?? "support",
                ["source"] = n.RestraintSource, ["name"] = n.Support?.Name ?? n.RestraintSource ?? "Support", ["hostId"] = n.Support?.SourceId,
            });
        var nodes = new JsonArray();
        foreach (var n in am.Nodes)
            nodes.Add((JsonNode)new JsonObject { ["node"] = n.Id, ["at"] = V3(n.At), ["storeyId"] = n.StoreyId, ["placed"] = n.Placed?.Id });
        var result = new JsonObject { ["supports"] = placed, ["derived"] = derived, ["nodes"] = nodes };
        if (withBars)
        {
            var bars = new JsonArray();
            foreach (var (id, name, storey, axis) in am.Axes())
                bars.Add((JsonNode)new JsonObject { ["id"] = id, ["name"] = name, ["storeyId"] = storey, ["points"] = new JsonArray(axis.Select(p => (JsonNode)V3(p)).ToArray()) });
            result["bars"] = bars;
        }
        return result;
    }

    /// <summary>The placed support's geometry: its anchor snapped; the glyphs themselves are drawn by the interface's overlays (visible or hidden as the Supports toggle says).</summary>
    static ElementGeometry? Geometry(Entity e, IModelView m, IServices services)
    {
        if (PlacedSupport.Read(e) is not { } p) return new ElementGeometry([], Diagnostics: ["The support has no anchor."]);
        return new ElementGeometry([], [], [p.At.Xy]);
    }
}
