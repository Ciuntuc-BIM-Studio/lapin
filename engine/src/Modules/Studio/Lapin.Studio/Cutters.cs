using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Cutter bodies (decision 1233, docs/plan-cutter-bodies.md): negative volumes an assembly's parts take away from each other, as a
/// door cuts its opening in its wall. A cutter is a body of a part made with <c>mode: "cutter"</c> (a shelf's pin holes), or a whole
/// Studio solid or placed part marked <c>cutter: true</c>. Its assembly is the group it stands in (a component's instance is one):
/// every other Studio solid or placed part of that group it reaches loses its volume, body by body, unless the cutter says which
/// (<c>cutOnly</c>: their ids; <c>cutFilter</c>: a word of the body's, the element's or its material's name, or its class).
///
/// <para>Nothing is stored on what is cut: the cut is worked out on every ask (<see cref="Apply"/>, a geometry filter reading the
/// group and its cutters through the tracking view), so moving the assembly, changing a parameter or removing the cutter rebuilds
/// it, and the cut parts keep their GlobalIds. A native element of the group (<see cref="Native"/>: a wall, a floor, a roof, a column,
/// a beam, a footing, a pile) is cut the same way, staying what it is, but only by a cutter that names it in <c>cutOnly</c>
/// (decision 4190): a cabinet's pin holes never drill the wall it was grouped with. A cutter draws as a ghost (its edges in <see cref="Color"/>, no faces): it has no
/// body of its own, so it takes no part in quantities, clashes, the model's mass or the IFC export, where each cut is an
/// <c>IfcOpeningElement</c> voiding the part it cuts (<see cref="CutterVoids"/>).</para>
/// </summary>
public static class Cutters
{
    /// <summary>The key a part's cutter body has among its geometry parts, before its name.</summary>
    public const string KeyPrefix = "cutter:";
    /// <summary>A Studio solid's or placed part's attribute: the whole of it is a cutter.</summary>
    public const string Flag = "cutter";
    /// <summary>A cutter's attribute: the ids of the only elements it cuts (none: all it reaches).</summary>
    public const string OnlyKey = "cutOnly";
    /// <summary>A cutter's attribute (or its part definition's): a word the body cut must have in its name, its element's, its material's or its class.</summary>
    public const string FilterKey = "cutFilter";
    /// <summary>The colour a cutter's ghost is drawn in.</summary>
    public const string Color = "#e8590c";
    /// <summary>A group of more members than this is no assembly cutters look through (an imported file's one group).</summary>
    public const int MaxMembers = 500;

    static bool True(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>Whether a Studio solid or placed part is a cutter as a whole.</summary>
    public static bool IsWhole(Entity e) => e.Str("operation") != null && True(e.Attrs[Flag]);

    static readonly ConditionalWeakTable<JsonObject, StrongBox<bool>> DefCutters = new();

    /// <summary>Whether a part's definition has a cutter body.</summary>
    public static bool HasCutterBodies(JsonObject? def) =>
        def != null && DefCutters.GetValue(def, d => new StrongBox<bool>((d["bodies"] as JsonArray ?? []).OfType<JsonObject>().Any(b => (string?)b["mode"] == PartBodies.Cutter))).Value;

    /// <summary>Whether an element cuts its assembly: a whole cutter, or a placed part with cutter bodies.</summary>
    public static bool IsCutter(IModelView m, Entity e) =>
        IsWhole(e) || Parts.IsInstance(e) && HasCutterBodies(Parts.DefOf(Parts.TypeOf(m, e)));

    /// <summary>
    /// A built element's parts split for the views: its own, and its cutters' as a ghost (their edges as lines in space, in
    /// <see cref="Color"/>). A whole cutter keeps none of its own. Null when it has no cutter part.
    /// </summary>
    internal static ElementGeometry? Ghost(Entity e, ElementGeometry g)
    {
        var whole = IsWhole(e);
        if (!whole && !g.Parts.Any(IsCutterPart)) return null;
        var own = whole ? [] : g.Parts.Where(p => !IsCutterPart(p)).ToList();
        var lines = new List<IReadOnlyList<Vec3>>();
        foreach (var p in g.Parts.Where(p => whole || IsCutterPart(p)))
        {
            var edges = p.Tessellate().Edges;
            for (var i = 0; i + 5 < edges.Length; i += 6)
                lines.Add([new Vec3(edges[i], edges[i + 1], edges[i + 2]), new Vec3(edges[i + 3], edges[i + 4], edges[i + 5])]);
        }
        var snaps = g.Snaps;
        return g with { Parts = own, Plan = whole ? null : g.Plan, Snaps = whole ? null : snaps, Instance = null, Lines = [.. g.Lines ?? [], .. lines], LineColor = Color, GhostLines = true, GhostReference = false };
    }

    static bool IsCutterPart(GeometryPart p) => p.Key?.StartsWith(KeyPrefix, StringComparison.Ordinal) == true;

    /// <summary>An element's cutter bodies in the world: all of a whole cutter's, else its part's cutter bodies; none for any other.</summary>
    public static List<GeometryPart> SolidsOf(IModelView m, Entity e, IServices? services)
    {
        if (!IsCutter(m, e)) return [];
        var raw = StudioModule.Build(e, m, services, raw: true);
        if (raw == null) return [];
        return IsWhole(e) ? [.. raw.Parts] : [.. raw.Parts.Where(IsCutterPart)];
    }

    /// <summary>The assembly an element stands in: its group's members other than itself, or none (no group, or one too big to be an assembly).</summary>
    public static List<Entity> AssemblyOf(IModelView m, Entity e)
    {
        if (Groups.Of(m, e.Id) is not { } group) return [];
        var ids = Groups.MembersOf(m, group.Id).ToList();
        if (ids.Count > MaxMembers) return [];
        return [.. ids.Where(id => id != e.Id).Select(m.Get).OfType<Entity>()];
    }

    /// <summary>Whether a Studio element can be cut by its assembly's cutters: a solid or a placed part that is no whole cutter.</summary>
    public static bool Cuttable(Entity e) => e.Str("operation") != null && StudioModule.Classes.Contains(e.Class) && !IsWhole(e) && !StudioModule.IsVoid(e);

    static readonly HashSet<string> NativeClasses = [IfcClass.Wall, IfcClass.Slab, IfcClass.Roof, IfcClass.Column, IfcClass.Beam, IfcClass.Footing, IfcClass.Pile];

    /// <summary>
    /// Whether an element is a native one a cutter of its group cuts when it names it (decision 4190): a wall, a floor, a roof, a
    /// column, a beam, a footing or a pile built by its own module (no Studio solid, no reference with its file's body).
    /// </summary>
    public static bool Native(Entity e) => NativeClasses.Contains(e.Class) && e.Str("operation") == null && !StoredBodies.Has(e);

    /// <summary>Whether a cutter names an element among the only ones it cuts.</summary>
    static bool Names(Entity cutter, string id) => cutter.Attrs[OnlyKey] is JsonArray only && only.Any(x => (string?)x == id);

    /// <summary>What a cutter may be told to cut (<c>cutOnly</c>): a Studio solid or placed part, or a native element.</summary>
    static bool Nameable(Entity e) => e.Str("operation") != null && StudioModule.Classes.Contains(e.Class) || Native(e);

    /// <summary>A native element's parts as its own module builds them (before any filter), for what reaches them.</summary>
    static ElementGeometry? NativeBuild(IModelView m, Entity e, IServices services) =>
        services.Get<IGeometryProducers>()?.Geometry(e.Class)?.Invoke(e, m, services);

    /// <summary>
    /// The elements a cutter names (<c>cutOnly</c>) that it cannot cut, each with why (decision 4193): one no cutter cuts (a door),
    /// one that shares no group with it, or a group too large to be an assembly. Elements that are gone are passed over.
    /// </summary>
    public static List<(Entity Target, string Why)> Uncut(IModelView m, Entity cutter, IServices? services = null)
    {
        var o = new List<(Entity, string)>();
        if (!IsCutter(m, cutter)) return o;
        // What it reaches and cannot cut: a body not closed, a boolean that fails (decision 4206).
        if (services != null) o.AddRange(Failed(m, cutter, services));
        if (cutter.Attrs[OnlyKey] is not JsonArray only || only.Count == 0) return o;
        var group = Groups.Of(m, cutter.Id);
        var large = group != null && Groups.MembersOf(m, group.Id).Skip(MaxMembers).Any();
        foreach (var id in only.Select(x => (string?)x).OfType<string>())
        {
            if (m.Get(id) is not { } t) continue;
            if (!Nameable(t) || IsWhole(t) || StudioModule.IsVoid(t)) o.Add((t, $"„{t.Name}” is not cut: a cutter cuts Studio solids, placed parts, walls, floors, roofs, columns, beams and foundations."));
            else if (group == null || Groups.Of(m, id)?.Id != group.Id) o.Add((t, $"„{t.Name}” is not cut: it is not in the cutter's group. Group the cutter with what it cuts."));
            else if (large) o.Add((t, $"„{t.Name}” is not cut: the cutter's group has more than {MaxMembers} members, too many to be an assembly."));
        }
        return o;
    }

    /// <summary>A cutter's geometry with what it names or reaches and cannot cut said in its diagnostics; null when it has nothing to say.</summary>
    internal static ElementGeometry? Said(Entity e, IModelView m, IServices? services, ElementGeometry g) =>
        IsCutter(m, e) && Uncut(m, e, services) is { Count: > 0 } uncut ? g with { Diagnostics = [.. g.Diagnostics ?? [], .. uncut.Select(u => u.Why)] } : null;

    /// <summary>A cutter's filter word: its own, else its part's.</summary>
    static string? FilterOf(IModelView m, Entity cutter) =>
        cutter.Str(FilterKey) is { Length: > 0 } own ? own
        : Parts.IsInstance(cutter) && (string?)Parts.DefOf(Parts.TypeOf(m, cutter))?[FilterKey] is { Length: > 0 } byPart ? byPart : null;

    /// <summary>Whether a cutter takes a body of an element away: the element among its only ones (when it names some), the body's words matching its filter.</summary>
    static bool Takes(IModelView m, Entity cutter, Entity target, GeometryPart part)
    {
        if (cutter.Attrs[OnlyKey] is JsonArray only && only.Count > 0 && !only.Any(x => (string?)x == target.Id)) return false;
        if (FilterOf(m, cutter) is not { } word) return true;
        bool Has(string? text) => text != null && text.Contains(word.Trim(), StringComparison.OrdinalIgnoreCase);
        return Has(part.Name) || Has(target.Name) || Has(part.Material is { } mat ? m.Get(mat)?.Name ?? mat : null) || Has(target.Str("exportAs") ?? target.Class)
            || Parts.IsInstance(target) && Has(Parts.TypeOf(m, target)?.Name);
    }

    /// <summary>The cutters of an element's assembly, each with its bodies in the world (none when it stands in no assembly).</summary>
    public static List<(Entity Cutter, List<GeometryPart> Bodies)> Of(IModelView m, Entity target, IServices? services)
    {
        var o = new List<(Entity, List<GeometryPart>)>();
        // A native element is cut only by the cutters that name it.
        var native = Native(target);
        if (!native && !Cuttable(target)) return o;
        foreach (var x in AssemblyOf(m, target))
            if (IsCutter(m, x) && (!native || Names(x, target.Id)) && SolidsOf(m, x, services) is { Count: > 0 } bodies) o.Add((x, bodies));
        return o;
    }

    /// <summary>
    /// An element's parts less what its assembly's cutters take from each (a geometry filter, <see cref="StudioModule.Apply"/>); null
    /// when nothing is taken. Not done for an export that writes openings apart (<see cref="GeometryOptions.CutOpenings"/> false):
    /// IFC gets the body whole and each cut an IfcOpeningElement.
    /// </summary>
    internal static ElementGeometry? Apply(Entity e, ElementGeometry g, IModelView m, IServices services)
    {
        if (g.Parts.Count == 0 || !Cuttable(e) && !Native(e) || services.Get<GeometryOptions>()?.CutOpenings == false) return null;
        var cutters = Of(m, e, services);
        if (cutters.Count == 0) return null;
        if (services.Get<ISolidBooleans>() is not { } booleans) return g with { Diagnostics = [.. g.Diagnostics ?? [], "Cutters need the boolean library (manifold), missing here."] };
        var problems = new List<string>();
        var changed = false;
        var parts = new List<GeometryPart>();
        foreach (var part in g.Parts)
        {
            var reaching = ReachingBy(m, e, part, cutters);
            if (reaching.Count == 0) { parts.Add(part); continue; }
            var tools = reaching.SelectMany(r => r.Bodies).ToList();
            // A body that is not closed is no solid a boolean can take (decision 4206): left whole, and said, not cut into nonsense.
            if (NotClosed(e, part) is { } open)
            {
                problems.Add(Why(e, part, reaching.Select(r => r.Cutter), open));
                parts.Add(part);
                continue;
            }
            try
            {
                if (booleans.Difference(part.Solid, [.. tools.Select(t => Flush.Proud(t, part.Solid))], part.Solid.Tag) is { } cut) parts.Add(part with { Solid = cut });
                changed = true;
            }
            catch (InvalidOperationException ex) { problems.Add(Why(e, part, reaching.Select(r => r.Cutter), Failure(ex))); parts.Add(part); }
        }
        if (!changed && problems.Count == 0) return null;
        return g with { Parts = parts, Instance = null, Diagnostics = problems.Count > 0 ? [.. g.Diagnostics ?? [], .. problems] : g.Diagnostics };
    }

    /// <summary>The cutters that reach a part of an element and take it, each with its bodies that reach it.</summary>
    static List<(Entity Cutter, List<Solid> Bodies)> ReachingBy(IModelView m, Entity target, GeometryPart part, List<(Entity Cutter, List<GeometryPart> Bodies)> cutters)
    {
        var box = Measure.Bounds(part.Solid);
        var o = new List<(Entity, List<Solid>)>();
        if (box is not { } b) return o;
        foreach (var (cutter, bodies) in cutters)
        {
            if (!Takes(m, cutter, target, part)) continue;
            var mine = bodies.Where(body => Measure.Bounds(body.Solid) is { } c && Meets(b, c)).Select(body => body.Solid).ToList();
            if (mine.Count > 0) o.Add((cutter, mine));
        }
        return o;
    }

    static readonly ConditionalWeakTable<Solid, StrongBox<int>> OpenOf = new();

    /// <summary>A solid's open edges (<see cref="Measure.OpenEdges"/>), counted once for as long as it is the same solid.</summary>
    static int Open(Solid s) => OpenOf.GetValue(s, x => new StrongBox<int>(Measure.OpenEdges(x))).Value;

    /// <summary>
    /// Why the tools cannot be taken from a part (decision 4206), or null when they can: its body is not closed (an open seam, or
    /// bodies only touching, edges shared by four faces), or the boolean fails. The boolean is the one the part's cut does, kept
    /// by the booleans' memo, so asking it again costs nothing.
    /// </summary>
    static string? Problem(Entity target, GeometryPart part, ISolidBooleans booleans, IReadOnlyList<Solid> tools)
    {
        if (NotClosed(target, part) is { } open) return open;
        try { booleans.Difference(part.Solid, [.. tools.Select(t => Flush.Proud(t, part.Solid))], part.Solid.Tag); return null; }
        catch (InvalidOperationException ex) { return Failure(ex); }
    }

    /// <summary>
    /// Why a Studio part's body is no solid a cutter can cut, or null when it is closed. A native element's is left to the boolean
    /// to judge: its module builds it of closed bodies, some of them meeting edge to edge (a wall's joins), which manifold takes.
    /// </summary>
    static string? NotClosed(Entity target, GeometryPart part) =>
        !Native(target) && Open(part.Solid) is var open and > 0
            ? $"its body is not closed ({open} open edge{(open == 1 ? "" : "s")}), and a cutter cuts closed bodies only"
                + (target.Str("operation") == "body" ? " (make it a Studio solid again from its element, or mend the mesh it came from)" : "")
            : null;

    static string Failure(InvalidOperationException ex) => $"the boolean failed ({ex.Message.TrimEnd('.')})";

    /// <summary>What a target says of the cutters that cannot cut a part of it, naming it and them.</summary>
    static string Why(Entity target, GeometryPart part, IEnumerable<Entity> cutters, string why)
    {
        var names = string.Join(", ", cutters.Select(c => $"„{c.Name}”").Distinct());
        var of = part.Name is { Length: > 0 } n && n != target.Name ? $" ({n})" : "";
        return $"„{target.Name}”{of} is not cut by {names}: {why}.";
    }

    /// <summary>
    /// The elements a cutter reaches and cannot cut, each with why (decision 4206): one whose body is not closed, or where the
    /// boolean fails. Asked inside another such ask (a placed part both cut and a cutter), none: it would go round.
    /// </summary>
    static List<(Entity Target, string Why)> Failed(IModelView m, Entity cutter, IServices services)
    {
        var o = new List<(Entity, string)>();
        if (_asking || services.Get<ISolidBooleans>() is not { } booleans) return o;
        _asking = true;
        try
        {
            foreach (var t in AssemblyOf(m, cutter))
            {
                var mine = Of(m, t, services).Where(c => c.Cutter.Id == cutter.Id).ToList();
                if (mine.Count == 0) continue;
                var built = Native(t) ? NativeBuild(m, t, services) : StudioModule.Build(t, m, services, raw: false);
                foreach (var part in built?.Parts ?? [])
                {
                    if (ReachingBy(m, t, part, mine) is not { Count: > 0 } reaching) continue;
                    if (Problem(t, part, booleans, [.. reaching.SelectMany(r => r.Bodies)]) is not { } why) continue;
                    o.Add((t, Why(t, part, [cutter], why)));
                    break;
                }
            }
        }
        finally { _asking = false; }
        return o;
    }

    [ThreadStatic] static bool _asking;

    /// <summary>
    /// What an element's assembly cuts from it, cutter body by cutter body, each as much of the body as lies in the element (for IFC:
    /// an opening each, its key the cutter's id, its body's name and the element's id). The bodies are the cutters' whole bodies that
    /// reach a part of it, as an opening's body passes through its wall.
    /// </summary>
    public static IEnumerable<(string Key, string Name, string CutterName, Solid Body)> Cuts(IModelView m, Entity e, IServices services)
    {
        var cutters = Of(m, e, services);
        if (cutters.Count == 0) yield break;
        // A native element (a wall of layers) gets one opening a cutter body, whatever number of its parts the body reaches.
        var native = Native(e);
        var built = native ? NativeBuild(m, e, services) : StudioModule.Build(e, m, services, raw: false);
        if (built == null) yield break;
        var seen = new HashSet<string>();
        foreach (var part in built.Parts)
        {
            var box = Measure.Bounds(part.Solid);
            if (box is not { } b) continue;
            foreach (var (cutter, bodies) in cutters)
            {
                if (!Takes(m, cutter, e, part)) continue;
                foreach (var body in bodies)
                    if (Measure.Bounds(body.Solid) is { } c && Meets(b, c) && seen.Add(native ? $"{cutter.Id}/{body.Key}" : $"{cutter.Id}/{body.Key}/{part.Key}"))
                        yield return (native ? $"{cutter.Id}/{body.Key}/{e.Id}" : $"{cutter.Id}/{body.Key}/{e.Id}/{part.Key}", body.Name, cutter.Name, body.Solid);
            }
        }
    }

    // ------------------------------------------------------------ commands

    internal static void Register(IModuleRegistry r)
    {
        // {ids, cutter?: bool, cutOnly?: ids or null, cutFilter?: text or null}: Studio solids or placed parts made cutters (or not),
        // what they cut narrowed; one undo step. cutOnly may name native elements of the cutter's group (a wall, a floor, a roof, a
        // column, a beam, a footing, a pile), which are cut only when named; anything else is refused.
        r.Command("setCutter", "Cutter", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select a Studio solid or a placed part.");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { } x && x.Str("operation") != null && StudioModule.Classes.Contains(x.Class) ? x : throw new CommandException("A cutter is a Studio solid or a placed part.");
                var attrs = e.CloneAttrs();
                if (a.ContainsKey("cutter")) { if ((bool?)a["cutter"] == true) attrs[Flag] = true; else attrs.Remove(Flag); }
                if (a.ContainsKey(OnlyKey))
                {
                    var only = (a["cutOnly"] as JsonArray)?.Select(n => (string?)n).OfType<string>().Where(t => t != e.Id).Distinct().ToList() ?? [];
                    foreach (var t in only)
                    {
                        var target = ctx.Model.Get(t) ?? throw new CommandException($"There is no {t}.");
                        if (!Nameable(target)) throw new CommandException($"„{target.Name}” cannot be cut by a cutter: it cuts Studio solids, placed parts, walls, floors, roofs, columns, beams and foundations.");
                    }
                    if (only.Count > 0) attrs[OnlyKey] = new JsonArray([.. only.Select(t => (JsonNode)t)]); else attrs.Remove(OnlyKey);
                }
                if (a.ContainsKey(FilterKey))
                {
                    if (((string?)a["cutFilter"])?.Trim() is { Length: > 0 } word) attrs[FilterKey] = word; else attrs.Remove(FilterKey);
                }
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

        // {id, hostId}: a placed part (a shelf, its pin holes) put into the assembly of another (a carcass): it stands where the host
        // stands, turned and mirrored as it is, and joins its group (one is made round the host when it has none). One undo step.
        r.Command("insertInto", "Insert into assembly", (ctx, a) => InsertInto(ctx, (string?)a["id"], (string?)a["hostId"]));

        // What an element cuts and what cuts it, its assembly and what it follows from it ({id}).
        r.Query("studio.cutters", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such element.");
            var group = Groups.Of(q.Model, e.Id);
            var assembly = AssemblyOf(q.Model, e);
            JsonArray Named(IEnumerable<Entity> xs) => new([.. xs.Select(x => (JsonNode)new JsonObject { ["id"] = x.Id, ["name"] = x.Name })]);
            var o = new JsonObject
            {
                ["cutter"] = IsCutter(q.Model, e), ["whole"] = IsWhole(e), ["bodies"] = Parts.IsInstance(e) && HasCutterBodies(Parts.DefOf(Parts.TypeOf(q.Model, e))),
                ["assembly"] = group == null ? null : new JsonObject { ["id"] = group.Id, ["name"] = group.Name, ["members"] = assembly.Count + 1 },
                [OnlyKey] = e.Attrs[OnlyKey]?.DeepClone(), [FilterKey] = e.Str(FilterKey),
                ["partFilter"] = Parts.IsInstance(e) ? (string?)Parts.DefOf(Parts.TypeOf(q.Model, e))?[FilterKey] : null,
            };
            // What it names or reaches and cannot cut, each with why (decisions 4193, 4206): never among what it cuts.
            var uncut = Uncut(q.Model, e, q.Services);
            if (IsCutter(q.Model, e))
                o["cuts"] = Named(assembly.Where(t => uncut.All(u => u.Target.Id != t.Id) && Cutters.Of(q.Model, t, q.Services).Any(c => c.Cutter.Id == e.Id) && Cuts(q.Model, t, q.Services).Any(c => c.Key.StartsWith(e.Id + "/", StringComparison.Ordinal))));
            o["cutBy"] = Named(Cutters.Of(q.Model, e, q.Services).Where(c => Cuts(q.Model, e, q.Services).Any(x => x.Key.StartsWith(c.Cutter.Id + "/", StringComparison.Ordinal))).Select(c => c.Cutter));
            // What it may cut: the Studio parts of its assembly, and the native elements, cut only when named.
            o["candidates"] = new JsonArray([.. assembly.Where(t => Cuttable(t) || Native(t)).Select(t => (JsonNode)(Native(t)
                ? new JsonObject { ["id"] = t.Id, ["name"] = t.Name, ["named"] = true } : new JsonObject { ["id"] = t.Id, ["name"] = t.Name }))]);
            if (uncut.Count > 0)
                o["uncut"] = new JsonArray([.. uncut.Select(u => (JsonNode)new JsonObject { ["id"] = u.Target.Id, ["name"] = u.Target.Name, ["why"] = u.Why })]);
            if (Parts.IsInstance(e) && Parts.DefOf(Parts.TypeOf(q.Model, e)) is { } def && Parts.Followed(q.Model, def, e) is { Count: > 0 } followed)
                o["follows"] = new JsonArray([.. followed.Select(kv => (JsonNode)new JsonObject { ["key"] = kv.Key, ["value"] = kv.Value?.DeepClone() })]);
            return o;
        });

        // Lapin's own parts for the Library (decision 1233): their .lapinpart files.
        r.Query("studio.builtinParts", (_, _) => new JsonArray([.. BuiltinParts.All.Select(x => (JsonNode)new JsonObject
        {
            ["key"] = x.Key, ["name"] = x.Name, ["description"] = x.Description, ["text"] = BuiltinParts.FileText(x),
        })]));
    }

    /// <summary>A placed part put into its host's assembly (<c>studio.insertInto</c>, <c>studio.placePart</c>'s <c>into</c>).</summary>
    internal static JsonObject InsertInto(ICommandContext ctx, string? id, string? hostId)
    {
        var e = ctx.Model.Get(id ?? "") is { } x && x.Str("operation") != null ? x : throw new CommandException("Select a placed part (a shelf, its pin holes) to insert.");
        var host = ctx.Model.Get(hostId ?? "") is { } h && h.Str("operation") != null ? h : throw new CommandException("Pick the part to insert it into (a carcass).");
        if (host.Id == e.Id) throw new CommandException("A part cannot be inserted into itself.");
        if (Parts.IsInstance(e) && Parts.IsInstance(host))
        {
            var attrs = e.CloneAttrs();
            attrs["at"] = host.Attrs["at"]?.DeepClone() ?? new JsonArray(0, 0);
            attrs["rotation"] = host.Num("rotation");
            if (host.Bool("mirror")) attrs["mirror"] = true; else attrs.Remove("mirror");
            // Its height over its storey: the host's, on the host's storey.
            var storey = Spatial.StoreyOf(ctx.Model, host.Id);
            if (Json.Number(host.Attrs["z"]) is { } z && z != 0) attrs["z"] = z; else attrs.Remove("z");
            ctx.Replace(e.With(attrs: attrs));
            if (storey != null && Spatial.StoreyOf(ctx.Model, e.Id)?.Id != storey.Id)
            {
                ctx.Unrelate(IfcClass.RelContainedInSpatialStructure, e.Id);
                Spatial.Contain(ctx, storey.Id, e.Id);
            }
        }
        var was = Groups.Of(ctx.Model, e.Id)?.Id;
        var group = Groups.Of(ctx.Model, host.Id) ?? Groups.Make(ctx, $"{host.Name} assembly", [host.Id]) ?? throw new CommandException($"„{host.Name}” cannot be in a group.");
        if (was != group.Id)
        {
            ctx.RelateAll(Groups.Rel, group.Id, [e.Id]);
            if (was != null) Groups.DropEmpty(ctx, [was]);
        }
        return new JsonObject { ["id"] = e.Id, ["hostId"] = host.Id, ["groupId"] = group.Id };
    }

    /// <summary>
    /// The placed part a point falls in on a storey, to insert into: the smallest by its plan footprint among the placed parts and
    /// Studio solids there that are no inserts themselves (no cutter, nothing followed), or null.
    /// </summary>
    internal static Entity? HostAt(ICommandContext ctx, string storeyId, Vec2 at, string exceptId)
    {
        Entity? best = null;
        var area = double.MaxValue;
        foreach (var x in ctx.Model.RelatedOf(storeyId, IfcClass.RelContainedInSpatialStructure).ToList())
        {
            if (x.Id == exceptId || !Parts.IsInstance(x) || IsCutter(ctx.Model, x)) continue;
            if (Parts.DefOf(Parts.TypeOf(ctx.Model, x)) is { } d && PartParams.ParamsOf(d).Any(PartParams.Follows)) continue;
            if (StudioModule.Build(x, ctx.Model, ctx.Services, raw: true) is not { Parts.Count: > 0 } g) continue;
            var boxes = g.Parts.Select(p => Measure.Bounds(p.Solid)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
            if (boxes.Count == 0) continue;
            var (x0, y0, x1, y1) = (boxes.Min(b => b.Min.X), boxes.Min(b => b.Min.Y), boxes.Max(b => b.Max.X), boxes.Max(b => b.Max.Y));
            if (at.X < x0 - 1e-6 || at.X > x1 + 1e-6 || at.Y < y0 - 1e-6 || at.Y > y1 + 1e-6) continue;
            var a = (x1 - x0) * (y1 - y0);
            if (a < area) { area = a; best = x; }
        }
        return best;
    }

    /// <summary>Whether two boxes overlap by more than a touch (a cutter lying on a face it does not enter cuts nothing).</summary>
    static bool Meets((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b)
    {
        const double eps = 1e-6;
        return a.Min.X < b.Max.X - eps && a.Max.X > b.Min.X + eps && a.Min.Y < b.Max.Y - eps && a.Max.Y > b.Min.Y + eps && a.Min.Z < b.Max.Z - eps && a.Max.Z > b.Min.Z + eps;
    }
}

/// <summary>A Studio element's cuts by its assembly's cutters, written to IFC as openings voiding it (decision 1233).</summary>
sealed class CutterVoids : IIfcElementVoids
{
    public IEnumerable<IfcElementVoid> VoidsOf(IModelView model, Entity element, IServices services) =>
        Cutters.Cuts(model, element, services).Select(c => new IfcElementVoid(c.Key, c.Name, $"Cut by {c.CutterName}", c.Body));
}
