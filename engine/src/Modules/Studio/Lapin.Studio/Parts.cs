using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Studio's parametric parts (docs/plan-studio-parametric.md §3.1, §9; decision 517, stage P0).
///
/// <para><b>The part</b> is a <see cref="StudioModule.TypeClass"/> (<c>LapinSolidType</c>) grown: besides its name and description
/// it may carry a part definition, <c>def</c>: <c>{ifcClass, params, bodies, description?, planSymbol?}</c>, the schema of the light
/// families of decision 515. Each parameter is <c>{key, label, kind (length, number, angle, bool), default}</c> with the optional
/// <c>unit</c>, <c>instance</c>, <c>published</c>, <c>group</c> and <c>description</c> kept for the parameter table (P1); each body a
/// closed outline on an origin plane of the part (xy lying, xz or yz standing) whose corners are numbers or formulas of the
/// parameters (<c>W - T</c>), pushed by a depth (a formula too), set off by an offset, made only when its <c>when</c> holds.</para>
///
/// <para><b>A placed part</b> is an ordinary Studio solid: class <see cref="InstanceClass"/> (a proxy, with <c>exportAs</c> the class the
/// definition names, so it is written to IFC as that class with the part's IfcTypeProduct; <c>studio.setClass</c> changes it as any
/// solid's), <c>operation: "part"</c>, typed by its part through <c>IfcRelDefinesByType</c> as <c>studio.setType</c> types any solid,
/// standing at <c>at: [x, y]</c> and <c>z</c> above its storey, turned by <c>rotation</c> (°), maybe <c>mirror</c>ed, with
/// <c>values</c> of its own over the part's defaults, and Studio's steps (<c>features</c>) done after its bodies. Its body is worked
/// out on every ask, never stored.</para>
///
/// <para><b>Every other Studio solid is a one-step part</b>: its recipe (operation, profile, guide, rail, features) stays on the
/// solid, and a type without <c>def</c> is the named type it always was; nothing of theirs changes. The part tree
/// (<c>studio.partTree</c>) shows both kinds the same way.</para>
/// </summary>
public static class Parts
{
    public const string TypeClass = StudioModule.TypeClass;
    public const string InstanceClass = IfcClass.BuildingElementProxy;
    public const string Operation = "part";
    public const string FileFormat = "lapinpart";
    public const string FileExtension = ".lapinpart";
    public const int FileVersion = 1;
    public static readonly string[] Planes = ["xy", "xz", "yz"];
    public static readonly string[] ParamKinds = ["length", "number", "angle", "bool", "text", "integer"];

    static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? (b ? 1 : 0) : Json.Number(n);
    static bool? Flag(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    static List<Param> Params(JsonObject def) =>
        [.. (def["params"] as JsonArray ?? []).OfType<JsonObject>().Select(p => new Param((string)p["key"]!, (string?)p["label"] ?? (string)p["key"]!, (string?)p["kind"] ?? "length", Num(p["default"]) ?? 0, p))];

    /// <summary>
    /// The values a body is built with: the part's defaults, an instance's own over them for its instance parameters, the derived
    /// ones worked out (<see cref="PartParams.Resolve"/>); texts are left out (formulas read numbers). Throws with the first value
    /// that does not hold (out of its bounds, a formula that does not read).
    /// </summary>
    public static Dictionary<string, double> Values(JsonObject def, JsonObject? own, JsonObject? over = null, JsonObject? follow = null)
    {
        var r = PartParams.Resolve(def, own, over, follow);
        if (r.Problems.Count > 0) throw new CommandException(r.Problems.Values.First());
        return r.Numbers;
    }

    /// <summary>
    /// A formula of a part's definition as the expression reads it: written as the Parts editor asks for it, with a leading
    /// <c>=</c> (<c>=W/2</c>), or without; the sign dropped (the Sagrada Família's finding 10, decision 4368). An <c>=</c> alone stays,
    /// to be refused as before.
    /// </summary>
    internal static string Formula(string text)
    {
        var t = text.Trim();
        return t.Length > 1 && t[0] == '=' ? t[1..].TrimStart() : t;
    }

    internal static double Eval(JsonNode? n, IReadOnlyDictionary<string, double> values, string what)
    {
        if (n is null) return 0;
        var text = n is JsonValue jv && jv.TryGetValue<double>(out var d) ? d.ToString("R", CultureInfo.InvariantCulture) : Formula(n.ToString());
        var (v, error) = Expr.TryEval(text, k => values.TryGetValue(k, out var x) ? x : null);
        return v ?? throw new CommandException($"{what}: {error}");
    }

    /// <summary>A body's local frame: its outline's x and y on the plane, its depth along the plane's normal.</summary>
    internal static (Vec3 U, Vec3 V, Vec3 N) Frame(string plane) => plane switch
    {
        "xz" => (new Vec3(1, 0, 0), Vec3.UnitZ, new Vec3(0, 1, 0)),
        "yz" => (new Vec3(0, 1, 0), Vec3.UnitZ, new Vec3(1, 0, 0)),
        _ => (new Vec3(1, 0, 0), new Vec3(0, 1, 0), Vec3.UnitZ),
    };

    internal static string BodyName(JsonObject b, int i) => (string?)b["name"] is { Length: > 0 } nm ? nm : $"Body {i}";

    /// <summary>An offset [x, y, z] of numbers or formulas; none is nothing.</summary>
    internal static Vec3 Offset(JsonNode? o, IReadOnlyDictionary<string, double> values, string name) =>
        o is JsonArray { Count: 3 } a ? new Vec3(Eval(a[0], values, name), Eval(a[1], values, name), Eval(a[2], values, name)) : default;

    /// <summary>The bodies of a part for some values, in the part's own frame (metres): each with its name and material role (<see cref="PartBodies"/>).</summary>
    public static List<(string Name, string? Material, Solid Solid)> Bodies(JsonObject def, IReadOnlyDictionary<string, double> values) =>
        [.. PartBodies.Build(def, values).Items.Where(i => !i.IsCutter && !i.IsDriving).Select(i => (i.Name, i.Material, i.Solid))];

    /// <summary>Every body of a part for some values, its cutters (decision 1233) and driving bodies (decision 3180) among them, each saying whether it is one.</summary>
    public static List<(string Name, string? Material, Solid Solid, bool Cutter, bool Driving)> AllBodies(JsonObject def, IReadOnlyDictionary<string, double> values) =>
        [.. PartBodies.Build(def, values).Items.Select(i => (i.Name, i.Material, i.Solid, i.IsCutter, i.IsDriving))];

    // ------------------------------------------------------------ sizes (docs/plan-parts-editor.md §2)

    /// <summary>The values of a part's size by its name, or null.</summary>
    internal static JsonObject? SizeOf(JsonObject? def, string? name) =>
        name == null ? null : (def?["sizes"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(z => string.Equals((string?)z["name"], name, StringComparison.OrdinalIgnoreCase))?["values"] as JsonObject;

    /// <summary>What a placed part says of its parameters: its size's values, its own over them.</summary>
    public static JsonObject? OwnOf(JsonObject? def, Entity e)
    {
        var own = e.Attrs["values"] as JsonObject;
        if (SizeOf(def, e.Str("size")) is not { } size) return own;
        var o = (JsonObject)size.DeepClone();
        foreach (var (k, v) in own ?? [])
        {
            if (o.Select(x => x.Key).FirstOrDefault(x => x.Equals(k, StringComparison.OrdinalIgnoreCase)) is { } had) o.Remove(had);
            o[k] = v?.DeepClone();
        }
        return o;
    }

    /// <summary>
    /// A placed part's values as its body is built with them: its own (and its size's) over what it follows from its assembly
    /// (<see cref="Followed"/>) over the part's defaults, the derived ones worked out.
    /// </summary>
    public static Dictionary<string, double> ValuesIn(IModelView m, JsonObject def, Entity e, JsonObject? over = null) =>
        Values(def, OwnOf(def, e), over, Followed(m, def, e));

    /// <summary>
    /// What a placed part takes from its assembly (decision 1233): for each of its parameters marked <c>follows</c>, the value of the
    /// parameter of that key of the assembly's host, the first placed part of the same group (by its order in the model) that follows
    /// nothing itself and has that parameter, worked out on every ask, never stored. Null when it follows nothing or stands in no group.
    /// </summary>
    public static JsonObject? Followed(IModelView m, JsonObject def, Entity e)
    {
        var keys = PartParams.ParamsOf(def).Where(PartParams.Follows).Select(p => (string)p["key"]!).ToList();
        if (keys.Count == 0 || Groups.Of(m, e.Id) is not { } group) return null;
        var members = Groups.MembersOf(m, group.Id).ToList();
        if (members.Count > Cutters.MaxMembers) return null;
        JsonObject? o = null;
        foreach (var hostId in members.Where(x => x != e.Id).OrderBy(m.Order))
        {
            if (m.Get(hostId) is not { } host || !IsInstance(host) || DefOf(TypeOf(m, host)) is not { } hostDef) continue;
            var hostParams = PartParams.ParamsOf(hostDef);
            if (hostParams.Any(PartParams.Follows)) continue;
            var resolved = PartParams.Resolve(hostDef, OwnOf(hostDef, host));
            foreach (var key in keys)
                if ((o == null || !o.ContainsKey(key)) && resolved.Numbers.FirstOrDefault(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase)) is { Key: not null } hit)
                    (o ??= [])[key] = hit.Value;
            if (o != null && o.Count == keys.Count) break;
        }
        return o;
    }

    /// <summary>A part's sizes checked: each a name of its own and values of the part's instance parameters (others are let go: a parameter gone or made the part's).</summary>
    static JsonArray CheckSizes(JsonArray given, List<JsonObject> ps)
    {
        var o = new JsonArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var z in given.OfType<JsonObject>())
        {
            var name = ((string?)z["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A size needs a name.");
            if (!names.Add(name)) throw new CommandException($"The part has a size „{name}” already.");
            var values = new JsonObject();
            foreach (var (k, v) in z["values"] as JsonObject ?? [])
                if (v != null && ps.FirstOrDefault(p => ((string?)p["key"])?.Equals(k, StringComparison.OrdinalIgnoreCase) == true) is { } p && PartParams.IsInstance(p) && !PartParams.IsDerived(p)
                    && (PartParams.IsText(p) || Num(v) != null))
                    values[(string)p["key"]!] = v.DeepClone();
            o.Add((JsonNode)new JsonObject { ["name"] = name, ["values"] = values });
        }
        return o;
    }

    /// <summary>A part definition as a command or a file gives it, checked: its parameters, bodies whose corners and depths read and make a body with the defaults.</summary>
    public static JsonObject Check(JsonNode? n)
    {
        if (n is not JsonObject o) throw new CommandException("A part is {params, bodies}.");
        var ps = new JsonArray();
        var keys = new List<string>();
        foreach (var p in o["params"] as JsonArray ?? [])
        {
            if (p is not JsonObject po) throw new CommandException("Each parameter has a key of letters and digits (W, Height, HasShelf).");
            var key = PartParams.ValidKey((string?)po["key"]);
            if (keys.Contains(key, StringComparer.OrdinalIgnoreCase)) throw new CommandException($"The parameter „{key}” is there twice.");
            keys.Add(key);
            // The parameter table (P1): kind, default or formula, unit, group, description, instance, published, min, max.
            ps.Add((JsonNode)PartParams.CheckOne(po, key));
        }
        // Derived parameters: their names known, no cycle (its path named); then every value worked out with the defaults.
        var checkedParams = ps.OfType<JsonObject>().ToList();
        PartParams.Order(checkedParams, strict: true);
        var resolved = PartParams.Resolve(new JsonObject { ["params"] = ps.DeepClone() }, null);
        if (resolved.Problems.Count > 0) throw new CommandException($"With its defaults: {resolved.Problems.Values.First()}");
        // A part's own sketches (§9 point 2), checked and solved with the defaults.
        var defaults = resolved.Numbers;
        // The part's own reference planes (the Parts editor window's P2): checked first, as sketches and bodies may stand on them.
        var planes = o["planes"] is JsonArray { Count: > 0 } givenPlanes ? PartPlanes.Check(givenPlanes, defaults) : null;
        var withPlanes = new JsonObject { ["planes"] = planes?.DeepClone() };
        var sketches = o["sketches"] is JsonArray { Count: > 0 } given ? PartSketches.Check(given, defaults, withPlanes) : null;
        var bodies = new JsonArray();
        foreach (var b in o["bodies"] as JsonArray ?? [])
        {
            if (b is not JsonObject bo) throw new CommandException("Each body is {plane, points, depth}.");
            if (bo["sketch"] is JsonValue sv && sv.TryGetValue<string>(out _))
            {
                bodies.Add((JsonNode)PartSketches.CheckBody(bo, sketches ?? []));
                PartBodies.CheckFields(bo, bodies.Count - 1, bodies, sketches ?? []);
                continue;
            }
            if (PartPanels.Is(bo))
            {
                bodies.Add((JsonNode)bo.DeepClone());
                PartBodies.CheckFields(bo, bodies.Count - 1, bodies, sketches ?? []);
                PartPanels.Check(bo, BodyName(bo, bodies.Count), defaults);
                continue;
            }
            if (PartMesh.Is(bo))
            {
                bodies.Add((JsonNode)bo.DeepClone());
                PartBodies.CheckFields(bo, bodies.Count - 1, bodies, sketches ?? []);
                PartMesh.Check(bo, BodyName(bo, bodies.Count));
                continue;
            }
            if (PartPrimitives.Is(bo))
            {
                bodies.Add((JsonNode)bo.DeepClone());
                PartBodies.CheckFields(bo, bodies.Count - 1, bodies, sketches ?? []);
                PartPrimitives.Check(bo, BodyName(bo, bodies.Count), defaults);
                continue;
            }
            if (PartSubD.Is(bo))
            {
                bodies.Add((JsonNode)bo.DeepClone());
                PartBodies.CheckFields(bo, bodies.Count - 1, bodies, sketches ?? []);
                PartSubD.Check(bo, BodyName(bo, bodies.Count));
                continue;
            }
            // A braid, carve or relief has no outline of its own: its own inputs are checked, then the part is built below.
            if (PartSculptural.IsSculpturalOp(bo))
            {
                bodies.Add((JsonNode)bo.DeepClone());
                PartBodies.CheckFields(bo, bodies.Count - 1, bodies, sketches ?? []);
                PartSculptural.Check(bo, BodyName(bo, bodies.Count));
                continue;
            }
            var plane = (string?)bo["plane"] ?? "xy";
            if (!PartPlanes.Accepts(withPlanes, plane)) throw new CommandException($"A body's plane is {PartPlanes.Choices(withPlanes)}.");
            // A corner's third number bends the side after it into an arc (the Trei Ierarhi finding 11, decision 4457).
            const string corners = "each [x, y], or [x, y, bulge] for an arc to the next corner (the bulge a number: tan of a quarter of the arc's turn, positive anticlockwise; 1 a half circle)";
            if (bo["points"] is not JsonArray { Count: >= 2 } pts || pts.Any(p => !PartBodies.CornerReads(p)) || pts.Count < 3 && !pts.Any(PartBodies.Bent))
                throw new CommandException($"A body's outline has three corners at least (two when a side is an arc), {corners}.");
            foreach (var hole in bo["holes"] as JsonArray ?? [])
                if (hole is not JsonArray hp || hp.Any(p => !PartBodies.CornerReads(p))) throw new CommandException($"A body's holes are lists of corners, {corners}.");
            bodies.Add((JsonNode)bo.DeepClone());
        }
        // Native elements the part holds (audit S6, PartMembers): a part of members only needs no body of its own.
        var members = o["members"] is JsonArray { Count: > 0 } givenMembers ? PartMembers.Check(givenMembers, defaults) : null;
        if (bodies.Count == 0 && members == null) throw new CommandException("A part has one body at least.");
        var cls = ((string?)o["ifcClass"])?.Trim() is { Length: > 3 } c && c.StartsWith("Ifc", StringComparison.Ordinal) ? c : IfcClass.BuildingElementProxy;
        var def = new JsonObject { ["ifcClass"] = cls, ["params"] = ps };
        // Its IFC predefined type (the Parts editor window's P5): one of its class's, written on every placed part's export.
        if (PredefinedOf(o) is { } pre) def["predefinedType"] = FitPredefined(cls, pre);
        if (planes != null) def["planes"] = planes;
        if (sketches != null) def["sketches"] = sketches;
        def["bodies"] = bodies;
        // A body's own steps (rotate, scale and steps on one body, PR 279): checked as the part's are.
        foreach (var bo in bodies.OfType<JsonObject>())
            if (bo["steps"] is JsonArray own) { if (own.Count > 0) bo["steps"] = PartBodies.CheckSteps(own, bodies, defaults, unions: false); else bo.Remove("steps"); }
        if (o["features"] is JsonArray { Count: > 0 } steps) def["features"] = PartBodies.CheckSteps(steps, bodies, defaults);
        if (o["sizes"] is JsonArray { Count: > 0 } sizes) def["sizes"] = CheckSizes(sizes, checkedParams);
        if (members != null)
        {
            def["members"] = members;
            if (o["memberJoins"] is JsonArray joins && PartMembers.CheckJoins(joins, members) is { Count: > 0 } kept) def["memberJoins"] = kept;
        }
        if (((string?)o["description"])?.Trim() is { Length: > 0 } desc) def["description"] = desc;
        if (((string?)o["planSymbol"])?.Trim() is { Length: > 0 } sym) def["planSymbol"] = sym;
        // What its cutter bodies take by default (decision 1233): a word of the bodies' names, their elements', materials' or classes.
        if (((string?)o[Cutters.FilterKey])?.Trim() is { Length: > 0 } word) def[Cutters.FilterKey] = word;
        // Built with its defaults: every corner, depth and condition reads, and something is made.
        // A part whose bodies' regions were lost on its sketch is kept, its Problems saying so (stage R2), not refused.
        if (AllBodies(def, Values(def, null)).Count == 0 && members == null && !(def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Any(PartSketches.FromRegions))
            throw new CommandException("With its defaults the part makes no body.");
        return def;
    }

    /// <summary>
    /// A definition whose bodies of formula corners are drawn from sketches of the part's own (audit S6: the part editor edits
    /// sketches, not corners), checked; the same bodies and volumes (<see cref="PartSketches.Constrain"/>). The definition as it was
    /// when it has no such body, or when its defaults do not build (it says why where it is used).
    /// </summary>
    public static JsonObject Sketched(JsonObject def)
    {
        if (!(def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Any(b => b["sketch"] == null && b["points"] is JsonArray)) return def;
        try
        {
            var (made, sketches) = PartSketches.Constrain(def);
            return sketches.Count == 0 ? def : Check(made);
        }
        catch (CommandException) { return def; }
    }

    /// <summary>Whether a command asked for the corners as sketches (<c>constrain: true</c>, as the interface makes every part).</summary>
    static bool Constrains(JsonObject a) => a["constrain"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// Drafted closed outlines made a part (a plan's lying, a section's or an elevation's standing): their corners from the lowest
    /// left one, in metres; the right-most corners following W and the top-most H when <paramref name="parameterize"/> (the width and
    /// height stretch the outline), each outline a body pushed by <paramref name="depth"/> (a parameter D).
    /// </summary>
    public static JsonObject FromOutlines(IReadOnlyList<IReadOnlyList<Vec2>> outlines, bool standing, double depth, bool parameterize)
    {
        var all = outlines.SelectMany(o => o).ToList();
        var (x0, y0, x1, y1) = (all.Min(p => p.X), all.Min(p => p.Y), all.Max(p => p.X), all.Max(p => p.Y));
        var (w, h) = (x1 - x0, y1 - y0);
        static JsonNode N(double v) => JsonValue.Create(Math.Round(v, 6))!;
        JsonNode X(double x) => parameterize && Math.Abs(x - x1) < 1e-6 ? "W" : parameterize && Math.Abs(x - x0) < 1e-6 ? N(0) : N(x - x0);
        JsonNode Y(double y) => parameterize && Math.Abs(y - y1) < 1e-6 ? "H" : parameterize && Math.Abs(y - y0) < 1e-6 ? N(0) : N(y - y0);
        var bodies = new JsonArray();
        var i = 0;
        foreach (var o in outlines)
            bodies.Add((JsonNode)new JsonObject
            {
                ["name"] = $"Body {++i}", ["plane"] = standing ? "xz" : "xy",
                ["points"] = new JsonArray(o.Select(p => (JsonNode)new JsonArray(X(p.X), Y(p.Y))).ToArray()),
                ["depth"] = parameterize ? "D" : N(depth),
            });
        var ps = new JsonArray();
        if (parameterize)
        {
            ps.Add((JsonNode)new JsonObject { ["key"] = "W", ["label"] = "Width", ["kind"] = "length", ["default"] = N(w) });
            ps.Add((JsonNode)new JsonObject { ["key"] = "H", ["label"] = standing ? "Height" : "Depth", ["kind"] = "length", ["default"] = N(h) });
            ps.Add((JsonNode)new JsonObject { ["key"] = "D", ["label"] = standing ? "Thickness" : "Height", ["kind"] = "length", ["default"] = N(depth) });
        }
        return new JsonObject { ["params"] = ps, ["bodies"] = bodies };
    }

    // ------------------------------------------------------------ instances

    /// <summary>A Studio solid placed from a part definition.</summary>
    public static bool IsInstance(Entity e) => e.Str("operation") == Operation;

    /// <summary>A placed part's, or a part type's, attribute (decision 4334): it is cut by the elements ranked over it in the cut order (null: as its type, else the project, says).</summary>
    public const string CutByOthersKey = "cutByOthers";

    /// <summary>
    /// Whether a placed part is cut by the elements ranked over it in the cut order (decision 4334): its own <see cref="CutByOthersKey"/>,
    /// else its part type's, else the project's (<see cref="CutOrder.PartsCut"/>, off unless a project saved before turned it on).
    /// </summary>
    public static bool CutByOthers(IModelView m, Entity e)
    {
        static bool? Said(Entity? x) => x?.Attrs[CutByOthersKey] is JsonValue v && v.TryGetValue(out bool b) ? b : null;
        return Said(e) ?? Said(TypeOf(m, e)) ?? CutOrder.PartsCut(m);
    }

    /// <summary>An element's part type: the <c>LapinSolidType</c> it is typed by, if any.</summary>
    public static Entity? TypeOf(IModelView m, Entity e) => Lapin.Platform.Types.Of(m, e, TypeClass);

    /// <summary>A part type's definition, when it has one (a type without is a plain solid type).</summary>
    public static JsonObject? DefOf(Entity? type) => type?.Attrs["def"] as JsonObject;

    static (Vec2 At, double Rotation, bool Mirror) Pose(Entity e) =>
        (Args.TryPoint(e.Attrs["at"]) ?? default, e.Num("rotation"), e.Bool("mirror"));

    /// <summary>
    /// A placed part's tilt (contract 1.5, decision 5015: a part placed by another program turned about any axis): 9 numbers, the
    /// images of its x, y and z axes, done after its mirror and before its rotation about z. Null when it stands upright, as every
    /// part placed in Lapin does.
    /// </summary>
    public const string TiltKey = "tilt";

    /// <summary>The tilt's axes (x, y, z images), or null when the part stands upright.</summary>
    public static (Vec3 X, Vec3 Y, Vec3 Z)? TiltOf(Entity e) =>
        e.Attrs[TiltKey] is JsonArray { Count: 9 } t && t.Select(Json.Number).ToList() is var n && n.All(x => x != null)
            ? (new Vec3(n[0]!.Value, n[1]!.Value, n[2]!.Value), new Vec3(n[3]!.Value, n[4]!.Value, n[5]!.Value), new Vec3(n[6]!.Value, n[7]!.Value, n[8]!.Value))
            : null;

    /// <summary>How an instance takes its part's frame into the world: points and directions, and whether it is turned over.</summary>
    internal static (Func<Vec3, Vec3> Place, Func<Vec3, Vec3> Dir, bool Mirror) Placing(Entity e, IModelView m)
    {
        var (at, rotation, mirror) = Pose(e);
        var z = Spatial.Elevation(m, e) + e.Num("z");
        var (c, s) = (Math.Cos(rotation * Math.PI / 180), Math.Sin(rotation * Math.PI / 180));
        var tilt = TiltOf(e);
        Vec3 Dir(Vec3 d)
        {
            d = new Vec3(mirror ? -d.X : d.X, d.Y, d.Z);
            if (tilt is { } t) d = t.X * d.X + t.Y * d.Y + t.Z * d.Z;
            return new Vec3(d.X * c - d.Y * s, d.X * s + d.Y * c, d.Z);
        }
        Vec3 Place(Vec3 p)
        {
            var d = Dir(p);
            return new Vec3(at.X + d.X, at.Y + d.Y, z + d.Z);
        }
        return (Place, Dir, mirror);
    }

    /// <summary>
    /// Where a part's own sketch lies in the world, solved with the defaults' offset (what the sketch editor edits): its origin and
    /// its (u, v) axes for a placed part, the part's own frame for the part itself (audit S11: the sketch's board, a reference plane).
    /// </summary>
    internal static (Vec3 Origin, Vec3 Right, Vec3 Up) SketchFrame(IModelView m, Entity? instance, JsonObject def, JsonObject sk)
    {
        var defaults = Values(def, null);
        // On an origin plane, or on one of the part's own (P2): its distance in the offset.
        var (u, v, _) = Frame(PartPlanes.Kind(def, (string?)sk["plane"]));
        Vec3 off = default;
        try { off = PartPlanes.Place(def, sk, defaults, "offset").Off; }
        catch (CommandException) { }
        if (instance == null || !IsInstance(instance)) return (off, u, v);
        var (place, dir, _) = Placing(instance, m);
        return (place(off), dir(u), dir(v));
    }

    /// <summary>A placed part's bodies in the world, one geometry part each; Studio's steps are done on each after.</summary>
    public static (List<GeometryPart> Parts, List<string> Problems) Build(Entity e, IModelView m)
    {
        var (parts, problems, _) = BuildShared(e, m);
        return (parts, problems);
    }

    /// <summary>
    /// A placed part's bodies in the world, and the shared body they are placed copies of (docs/plan-instancing.md, decision 520
    /// P3): placed parts of one part with the same values (each instance's own, the defaults, the type's and the derived ones
    /// worked out) share one body, built once (<see cref="SetOf"/>), its key <see cref="SharedKey"/>; each is that body moved and
    /// turned (a mirrored one shares the mirrored body). Null shared when it builds no body.
    /// </summary>
    public static (List<GeometryPart> Parts, List<string> Problems, SharedInstance? Shared) BuildShared(Entity e, IModelView m)
    {
        var type = TypeOf(m, e);
        if (DefOf(type) is not { } def) return ([], ["Its part is gone, or no longer has a definition."], null);
        Dictionary<string, double> values;
        try { values = ValuesIn(m, def, e); }
        catch (CommandException ex) { return ([], [ex.Message], null); }
        var set = SetOf(type!.Id, def, values);
        if (set.Error is { } error) return ([], [error], null);
        var (at, rotation, mirror) = Pose(e);
        // The placed part's own material over every body's, its part's for the bodies without one (forum topic 60).
        var (over, fallback) = (StudioModule.OwnMaterial(m, e), StudioModule.OwnMaterial(m, type));
        var local = set.Local(m, mirror, over, fallback);
        // Nothing built still tells why (a body's regions lost on its sketch, stage R2).
        if (local.Count == 0) return ([], [.. set.Problems], null);
        var z = Spatial.Elevation(m, e) + e.Num("z");
        var xf = Xf(at, z, rotation, TiltOf(e));
        var parts = local.Select(p => p with { Solid = StoredBodies.Place(p.Solid, xf) }).ToList();
        return (parts, [.. set.Problems], new SharedInstance(set.KeyOf(mirror, over, fallback), xf) { Local = local });
    }

    /// <summary>A placed part's placement: 12 numbers, the images of x, y, z and the origin (<see cref="StoredBodies.Place"/>), its tilt if any, a turn about z and a move.</summary>
    static double[] Xf(Vec2 at, double z, double rotation, (Vec3 X, Vec3 Y, Vec3 Z)? tilt = null)
    {
        var (c, s) = (Math.Cos(rotation * Math.PI / 180), Math.Sin(rotation * Math.PI / 180));
        if (tilt is not { } t) return [c, s, 0, -s, c, 0, 0, 0, 1, at.X, at.Y, z];
        Vec3 R(Vec3 d) => new(d.X * c - d.Y * s, d.X * s + d.Y * c, d.Z);
        var (x, y, w) = (R(t.X), R(t.Y), R(t.Z));
        return [x.X, x.Y, x.Z, y.X, y.Y, y.Z, w.X, w.Y, w.Z, at.X, at.Y, z];
    }

    // ------------------------------------------------------------ shared bodies (P3)

    const int BodyCacheSize = 256;

    /// <summary>A part's bodies per set of values, by the part's definition (its JSON node: a changed part is a new node).</summary>
    static readonly ConditionalWeakTable<JsonObject, BodyCache> BodyCaches = new();

    /// <summary>A body turned over x (x → −x): its faces' loops run the other way, their normals mirrored.</summary>
    static Solid Mirrored(Solid s) => new(
        [.. s.Vertices.Select(v => new Vec3(-v.X, v.Y, v.Z))],
        [.. s.Faces.Select(f => f with { Outer = [.. f.Outer.Reverse()], Holes = [.. f.Holes.Select(h => h.Reverse().ToArray())], Normal = new Vec3(-f.Normal.X, f.Normal.Y, f.Normal.Z) })],
        s.Tag);

    /// <summary>Values written one way: keys in order, numbers round-trip.</summary>
    internal static string Canonical(IReadOnlyDictionary<string, double> values) =>
        string.Join(";", values.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(kv => kv.Key + "=" + kv.Value.ToString("R", CultureInfo.InvariantCulture)));

    static string Hex(string text) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

    /// <summary>
    /// The key placed parts share a body by: the part's id, then a hash of its definition and of the values the body is built with
    /// (those its bodies and sketches name, derived ones worked out; a count or a text they never read splits nothing), the same
    /// in every session for the same part and values.
    /// </summary>
    public static string SharedKey(string partId, JsonObject def, IReadOnlyDictionary<string, double> values) => SetOf(partId, def, values).Key;

    /// <summary>A part's bodies for some values, built once per definition and set of values (256 sets kept per definition).</summary>
    internal static BodySet SetOf(string partId, JsonObject def, IReadOnlyDictionary<string, double> values)
    {
        var cache = BodyCaches.GetValue(def, _ => new BodyCache());
        string canonical;
        lock (cache)
        {
            cache.Names ??= PartParams.Sites(def).Where(x => !x.Where.StartsWith("the formula of ", StringComparison.Ordinal))
                .SelectMany(x => PartParams.NamesIn(x.Text)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var names = cache.Names;
            canonical = Canonical(values.Where(kv => names.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));
            // Built before the host gave its booleans (cuts and steps left out): built again once they are there.
            var by = PartBodies.HasBooleans ? canonical : canonical + "|plain";
            if (cache.By.TryGetValue(by, out var hit)) return hit;
            // In the keys' order a load gives them: a project opened again keeps its parts' shared bodies' keys.
            cache.Hash ??= Hex(CanonicalJson.Text(def));
            var frozen = new Dictionary<string, double>(values, StringComparer.OrdinalIgnoreCase);
            var set = new BodySet($"part:{partId}:{Hex(cache.Hash + "|" + canonical)}", () =>
            {
                Interlocked.Increment(ref cache.Builds);
                try
                {
                    var made = PartBodies.Build(def, frozen);
                    return ([.. made.Items.Select(i => (i.Name, i.Material, i.Solid, i.IsCutter, i.IsDriving))], null, made.Problems);
                }
                catch (CommandException ex) { return (null, ex.Message, []); }
            });
            cache.By[by] = set;
            cache.Order.Enqueue(by);
            while (cache.Order.Count > BodyCacheSize) cache.By.Remove(cache.Order.Dequeue());
            return set;
        }
    }

    /// <summary>How many sets of values a part's definition has had its bodies built for (the tests' counter).</summary>
    public static int BodyBuilds(JsonObject def) => BodyCaches.TryGetValue(def, out var c) ? Volatile.Read(ref c.Builds) : 0;

    /// <summary>An instance's own values over <paramref name="had"/>: each the part's parameter of that key, checked a number; null takes the default back.</summary>
    static JsonObject Own(Entity type, JsonObject values, JsonObject? had)
    {
        var keys = Params(DefOf(type)!).ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);
        var o = had?.DeepClone() as JsonObject ?? new JsonObject();
        foreach (var (k, v) in values)
        {
            if (!keys.TryGetValue(k, out var p)) throw new CommandException($"„{type.Name}” has no parameter „{k}”.");
            if (v == null) { o.Remove(p.Key); continue; }
            // A derived parameter is its formula's; a type parameter is the part's, the same for every placed part.
            if (PartParams.FormulaOf(p.Source) is { } f) throw new CommandException($"{p.Label} is worked out by its formula ({f}): a placed part takes no value of its own for it.");
            if (!PartParams.IsInstance(p.Source)) throw new CommandException($"{p.Label} is a type parameter, one value for every placed part: change it on the part.");
            if (p.Kind == "text") { o[p.Key] = v is JsonValue tv && tv.TryGetValue<string>(out var s) ? s : v.ToJsonString(); continue; }
            var x = Num(v) ?? throw new CommandException($"{p.Label} is a number.");
            if (PartParams.OutOfBounds(p.Source, x) is { } why) throw new CommandException(why);
            o[p.Key] = x;
        }
        return o;
    }

    /// <summary>The values an instance keeps when it takes another part: those the new part has a parameter for.</summary>
    public static JsonObject? Kept(Entity type, JsonObject? values)
    {
        if (values == null || DefOf(type) is not { } def) return null;
        var keys = Params(def).Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var o = new JsonObject();
        foreach (var (k, v) in values) if (keys.Contains(k)) o[k] = v?.DeepClone();
        return o.Count == 0 ? null : o;
    }

    /// <summary>A part type, one with a definition when <paramref name="withDef"/>.</summary>
    public static Entity Require(IModelView m, string? id, bool withDef = true)
    {
        var e = m.Get(id ?? "") is { Class: TypeClass } t ? t : throw new CommandException("There is no such part.");
        if (withDef && DefOf(e) == null) throw new CommandException($"„{e.Name}” is a solid type with no part definition.");
        return e;
    }

    /// <summary>The part <paramref name="id"/> names, itself or as one of its placed parts.</summary>
    static Entity PartOrPlaced(IModelView m, string? id) =>
        m.Get(id ?? "") is { } x && IsInstance(x) && TypeOf(m, x) is { } t ? Require(m, t.Id) : Require(m, id);

    /// <summary>How many elements a part types.</summary>
    public static int Uses(IModelView m, Entity type) => m.RelatedOf(type.Id, IfcClass.RelDefinesByType).Count();

    // ------------------------------------------------------------ the commands (the families' shortcuts call these)

    public static JsonNode? Create(ICommandContext ctx, JsonObject a, string fallbackName)
    {
        PartBodies.Use(ctx.Services);
        // catalogue def: The part's definition: {params, bodies, sketches?, features?, sizes?, ifcClass?, predefinedType?, description?}. A body drawn by its own corners is {name?, plane: "xy" | "xz" | "yz", points: [[x, y]…], holes?: [[[x, y]…]…], depth, offset?, mode?, op?, material?, when?}; a corner [x, y, bulge] bends the side to the next corner into an arc (the bulge: tan of a quarter of its turn, positive anticlockwise; 1 a half circle; two corners of bulge 1 a circle). A hole touching or crossing its outline is taken out of it (a notch). A body's key that no body reads is refused, naming the nearest known one.
        PartKeys.Refuse(a["def"], null);
        var def = Check(a["def"]);
        if (Constrains(a)) def = Sketched(def);
        var e = new Entity(ctx.NewId(), TypeClass, ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : fallbackName, new JsonObject { ["def"] = def });
        ctx.Add(e);
        return new JsonObject { ["id"] = e.Id };
    }

    /// <summary>A definition's predefined type as given (upper case), null when none.</summary>
    public static string? PredefinedOf(JsonNode? def) => ((string?)def?["predefinedType"])?.Trim() is { Length: > 0 } p ? p.ToUpperInvariant() : null;

    /// <summary>
    /// <paramref name="predefined"/> when it is one of <paramref name="cls"/>'s predefined types in IFC4 or IFC 4.3 (USERDEFINED and
    /// NOTDEFINED when the class has any); refused otherwise, naming those it has.
    /// </summary>
    public static string FitPredefined(string cls, string predefined)
    {
        if (IfcReclass.Fits(cls, predefined)) return predefined;
        var (types, has) = IfcPredefinedTypes.Of(cls);
        if (!has || types == null) throw new CommandException($"{cls} has no predefined type in IFC.");
        throw new CommandException($"„{predefined}” is not a predefined type of {cls}: {string.Join(", ", types.Order(StringComparer.Ordinal).Append("USERDEFINED").Append("NOTDEFINED"))}.");
    }

    /// <summary>
    /// <c>studio.setPartClass {id, ifcClass?, predefinedType?}</c> (the Parts editor window's P5, docs/plan-parts-editor-window.md §4.4): the
    /// part's IFC class and predefined type chosen (<c>id</c> the part or one of its placed parts), one undo step; its placed parts follow
    /// (<see cref="Update"/>: written as the new class; the predefined type is read from the part on every export). A class whose
    /// predefined types do not hold the part's drops it (<c>dropped</c>); <c>predefinedType</c> null or empty takes it away.
    /// </summary>
    public static JsonNode? SetClass(ICommandContext ctx, JsonObject a)
    {
        var e = PartOrPlaced(ctx.Model, (string?)a["id"]);
        var def = (JsonObject)DefOf(e)!.DeepClone();
        var cls = (string?)def["ifcClass"] ?? InstanceClass;
        if (a.ContainsKey("ifcClass"))
        {
            var given = ((string?)a["ifcClass"])?.Trim();
            if (given is not { Length: > 3 } || !given.StartsWith("Ifc", StringComparison.Ordinal)) throw new CommandException("An IFC class, as IfcFurnishingElement.");
            cls = given;
            def["ifcClass"] = cls;
        }
        string? dropped = null;
        if (a.ContainsKey("predefinedType"))
        {
            // catalogue predefinedType: one of the class's predefined types in IFC (studio.partClass lists them); null or empty takes it away.
            if (((string?)a["predefinedType"])?.Trim() is { Length: > 0 } pre) def["predefinedType"] = FitPredefined(cls, pre.ToUpperInvariant());
            else def.Remove("predefinedType");
        }
        else if (PredefinedOf(def) is { } had && !IfcReclass.Fits(cls, had)) { def.Remove("predefinedType"); dropped = had; }
        Update(ctx, new JsonObject { ["def"] = def }, e);
        var o = new JsonObject { ["ifcClass"] = cls, ["predefinedType"] = PredefinedOf(def) };
        if (dropped != null) o["dropped"] = dropped;
        return o;
    }

    /// <summary>
    /// <c>studio.partClass {id}</c>: what the Parts editor shows with nothing selected: the part's IFC class, predefined type, the
    /// predefined types its class has (sorted; none for a class with no PredefinedType), and its category in drawings and Visibility /
    /// Graphics, which follows the class (worked out, never stored).
    /// </summary>
    public static JsonNode ClassInfo(IModelView m, JsonObject a)
    {
        var e = PartOrPlaced(m, (string?)a["id"]);
        var def = DefOf(e)!;
        var cls = (string?)def["ifcClass"] ?? InstanceClass;
        var (types, has) = IfcPredefinedTypes.Of(cls);
        var list = has && types != null ? types.Order(StringComparer.Ordinal).Append("USERDEFINED").Append("NOTDEFINED").ToList() : [];
        return new JsonObject
        {
            ["id"] = e.Id, ["ifcClass"] = cls, ["predefinedType"] = PredefinedOf(def),
            ["predefinedTypes"] = new JsonArray([.. list.Select(x => (JsonNode)x)]),
            ["category"] = Lapin.Drawing.LineStyles.CategoryOf(cls) ?? "other",
        };
    }

    /// <summary>A part changed ({name?, def?}): its instances follow (their own values kept where it still has the parameter).</summary>
    public static JsonNode? Update(ICommandContext ctx, JsonObject a, Entity e)
    {
        var attrs = e.CloneAttrs();
        PartBodies.Use(ctx.Services);
        if (a["def"] != null) attrs["def"] = Check(a["def"]);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : null;
        ctx.Replace(e.With(name: name, attrs: attrs));
        // The class it is written as follows on the placed parts that had the part's (one given another by hand keeps it).
        var (was, now) = ((string?)DefOf(e)?["ifcClass"] ?? InstanceClass, (string?)(attrs["def"] as JsonObject)?["ifcClass"] ?? InstanceClass);
        if (was != now)
            foreach (var x in ctx.Model.RelatedOf(e.Id, IfcClass.RelDefinesByType).Where(IsInstance).ToList())
            {
                if ((x.Str("exportAs") ?? x.Class) != was) continue;
                var xa = x.CloneAttrs();
                if (now == x.Class) xa.Remove("exportAs"); else xa["exportAs"] = now;
                ctx.Replace(x.With(attrs: xa));
            }
        return null;
    }

    /// <summary>
    /// A part taken out (forum topic 451, item 4): refused while objects are of it or something else names it (a device type drawn
    /// with it, another part's definition), unless <paramref name="replaceWith"/>, another part, takes its place: its objects are of
    /// that one then (their ids kept, their own values kept where it has the parameter), and what named it names that one. One step.
    /// </summary>
    public static JsonNode? Delete(ICommandContext ctx, Entity e, string? replaceWith = null)
    {
        if (replaceWith != null)
        {
            var other = Require(ctx.Model, replaceWith);
            if (other.Id == e.Id) throw new CommandException("A part cannot take its own place.");
            Replace(ctx, e, other);
        }
        var used = Uses(ctx.Model, e);
        if (used > 0) throw new CommandException($"{used} object{(used == 1 ? " is" : "s are")} of „{e.Name}”: delete them first, or choose a part to take its place.");
        if (NamedBy(ctx.Model, e) is { } by) throw new CommandException($"„{e.Name}” is used by „{by.Name}” ({ctx.Describe(by.Class)?.Label ?? by.Class}): delete it first, or choose a part to take its place.");
        ctx.Remove(e.Id);
        return null;
    }

    /// <summary>The objects of <paramref name="e"/> made of <paramref name="other"/>, and what names it made to name that one.</summary>
    static void Replace(ICommandContext ctx, Entity e, Entity other)
    {
        var def = DefOf(other);
        var keys = def == null ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) : Params(def).Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cls = (string?)def?["ifcClass"] ?? InstanceClass;
        foreach (var x in ctx.Model.RelatedOf(e.Id, IfcClass.RelDefinesByType).ToList())
        {
            ctx.Relate(IfcClass.RelDefinesByType, other.Id, x.Id);
            if (!IsInstance(x)) continue;
            var xa = x.CloneAttrs();
            if (cls == x.Class) xa.Remove("exportAs"); else xa["exportAs"] = cls;
            if (xa["values"] is JsonObject values)
            {
                foreach (var k in values.Select(v => v.Key).Where(k => !keys.Contains(k)).ToList()) values.Remove(k);
                if (values.Count == 0) xa.Remove("values");
            }
            if (xa["size"] != null && SizeOf(def, x.Str("size")) == null) xa.Remove("size");
            ctx.Replace(x.With(attrs: xa));
        }
        foreach (var by in ctx.Model.AnyOrder.Where(x => x.Id != e.Id && Names(x.Attrs, e.Id)).ToList())
            ctx.Replace(by.With(attrs: (JsonObject)Renamed(by.Attrs, e.Id, other.Id)));
    }

    /// <summary>
    /// What else names a part by its id in its attributes (a device type drawn with it, another part's definition), those in
    /// <paramref name="leaving"/> left out: the first, null when nothing does.
    /// </summary>
    public static Entity? NamedBy(IModelView m, Entity part, IReadOnlySet<string>? leaving = null) =>
        m.AnyOrder.FirstOrDefault(x => x.Id != part.Id && leaving?.Contains(x.Id) != true && Names(x.Attrs, part.Id));

    /// <summary>Whether a value holds <paramref name="id"/> as one of its strings (whole, not inside another).</summary>
    static bool Names(JsonNode? n, string id) => n switch
    {
        JsonObject o => o.Any(kv => Names(kv.Value, id)),
        JsonArray a => a.Any(x => Names(x, id)),
        JsonValue v => v.TryGetValue<string>(out var s) && s == id,
        _ => false,
    };

    /// <summary>A copy of a value with each string <paramref name="from"/> made <paramref name="to"/>.</summary>
    static JsonNode Renamed(JsonNode n, string from, string to) => n switch
    {
        JsonObject o => new JsonObject(o.Select(kv => KeyValuePair.Create(kv.Key, kv.Value == null ? null : (JsonNode?)Renamed(kv.Value, from, to)))),
        JsonArray a => new JsonArray([.. a.Select(x => x == null ? null : Renamed(x, from, to))]),
        JsonValue v when v.TryGetValue<string>(out var s) && s == from => JsonValue.Create(to),
        _ => n.DeepClone(),
    };

    /// <summary>
    /// Purge unused parts (forum topic 451, item 4): every part no object is of and nothing names, taken out in one step (a part
    /// named only by one going too goes with it). Their names, sorted.
    /// </summary>
    public static JsonNode Purge(ICommandContext ctx)
    {
        var parts = ctx.Model.OfClass(TypeClass).Where(e => DefOf(e) != null).ToList();
        var going = new HashSet<string>();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var p in parts)
                if (!going.Contains(p.Id) && Uses(ctx.Model, p) == 0 && NamedBy(ctx.Model, p, going) == null) { going.Add(p.Id); changed = true; }
        }
        var names = parts.Where(p => going.Contains(p.Id)).Select(p => p.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var id in going) ctx.Remove(id);
        return new JsonObject { ["removed"] = new JsonArray([.. names.Select(n => (JsonNode)n)]) };
    }

    /// <summary>A part placed: {storeyId, at: [x, y], z?, rotation?, mirror?, values?}.</summary>
    public static JsonNode? Place(ICommandContext ctx, JsonObject a, Entity type)
    {
        var def = DefOf(type)!;
        var storey = Spatial.Require(ctx.Model, (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id, IfcClass.BuildingStorey);
        var at = Args.Point(a["at"], "where it stands");
        var attrs = new JsonObject { ["operation"] = Operation, ["at"] = new JsonArray(at.X, at.Y), ["rotation"] = Json.Number(a["rotation"]) ?? 0 };
        if ((string?)def["ifcClass"] is { } cls && cls != InstanceClass) attrs["exportAs"] = cls;
        if (Json.Number(a["z"]) is { } z) attrs["z"] = z;
        if (a["mirror"] is JsonValue mv && mv.TryGetValue<bool>(out var mirror) && mirror) attrs["mirror"] = true;
        if (a["values"] is JsonObject values && Own(type, values, null) is { Count: > 0 } own) attrs["values"] = own;
        if (((string?)a["size"])?.Trim() is { Length: > 0 } size) attrs["size"] = SizeOf(def, size) != null ? size : throw new CommandException($"„{type.Name}” has no size „{size}”.");
        var e = new Entity(ctx.NewId(), InstanceClass, type.Name, attrs);
        ctx.Add(e);
        Spatial.Contain(ctx, storey.Id, e.Id);
        ctx.Relate(IfcClass.RelDefinesByType, type.Id, e.Id);
        return new JsonObject { ["id"] = e.Id };
    }

    /// <summary>Instances' own values ({ids, values}: a value null goes back to the part's default).</summary>
    public static JsonNode? SetValues(ICommandContext ctx, JsonObject a)
    {
        foreach (var id in Args.Ids(a))
        {
            var e = ctx.Model.Get(id) is { } x && IsInstance(x) ? x : throw new CommandException("Not a placed part.");
            var type = TypeOf(ctx.Model, e) is { } t && DefOf(t) != null ? t : throw new CommandException("Its part is gone.");
            var attrs = e.CloneAttrs();
            var own = Own(type, a["values"] as JsonObject ?? [], e.Attrs["values"] as JsonObject);
            if (own.Count == 0) attrs.Remove("values"); else attrs["values"] = own;
            ctx.Replace(e.With(attrs: attrs));
            // Built with them, or refused with why.
            if (Build(ctx.Model.Get(id)!, ctx.Model).Problems is [{ } problem, ..]) throw new CommandException(problem);
        }
        return null;
    }

    /// <summary>
    /// <c>element.setParam</c> on a placed part, named after one of its part's parameters (by key or label, no property set): this
    /// object's own value, as <c>studio.setPartValues</c> sets it, in the same undo step, rather than a user parameter of the same
    /// name beside it (which the part would never read). A formula is refused: a part's formulas are the part's own.
    /// </summary>
    public sealed class OwnValues : IDrivenElements
    {
        public bool Drives(IModelView m, Entity e) => IsInstance(e) && TypeOf(m, e) is { } t && DefOf(t) is { } def && Params(def).Count > 0;

        public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome)
        {
            if (edit.Command != "element.setParam" || edit.Args["pset"] != null || ((string?)edit.Args["name"])?.Trim() is not { Length: > 0 } name) return;
            foreach (var id in edit.Ids)
            {
                var e = ctx.Model.Get(id)!;
                var type = TypeOf(ctx.Model, e)!;
                var p = Params(DefOf(type)!).FirstOrDefault(x => string.Equals(x.Key, name, StringComparison.OrdinalIgnoreCase))
                    ?? Params(DefOf(type)!).FirstOrDefault(x => string.Equals(x.Label, name, StringComparison.OrdinalIgnoreCase));
                if (p == null) continue;
                if (edit.Args[ParamFormulas.Key] != null) throw new CommandException($"{p.Label} is a parameter of the part „{type.Name}”: its formula is the part's, set in the Parts editor (studio.updatePartParam).");
                SetValues(ctx, new JsonObject { ["ids"] = new JsonArray(id), ["values"] = new JsonObject { [p.Key] = edit.Args["value"]?.DeepClone() } });
                outcome.Handled.Add(id);
            }
        }
    }

    /// <summary>Drafted closed outlines of a view made a part ({viewId, ids, name, depth, parameterize? (default true), ifcClass?}); the drafting stays.</summary>
    public static JsonNode? FromSketch(ICommandContext ctx, JsonObject a, string fallbackName)
    {
        var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
        var outlines = new List<IReadOnlyList<Vec2>>();
        foreach (var id in Args.Ids(a))
        {
            var e = ctx.Model.Get(id) ?? throw new CommandException("Something chosen is gone.");
            if (e.Attrs["shape"] is not JsonObject shape) continue;
            if ((string?)shape["type"] == "polyline" && shape["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var closed) && closed)
                outlines.Add([.. Args.StoredPoints(shape["pts"])]);
            else if ((string?)shape["type"] == "circle" && Args.TryPoint(shape["c"]) is { } c && Json.Number(shape["r"]) is { } rad)
                outlines.Add([.. Enumerable.Range(0, Chords.Circle(rad)).Select(k => c + new Vec2(Math.Cos(2 * Math.PI * k / Chords.Circle(rad)), Math.Sin(2 * Math.PI * k / Chords.Circle(rad))) * rad)]);
        }
        if (outlines.Count == 0) throw new CommandException("A part is made of closed outlines: closed polylines, rectangles or circles.");
        var standing = view.Str("kind") is "section" or "elevation";
        var def = FromOutlines(outlines, standing, Json.Number(a["depth"]) ?? 0.5, a["parameterize"] is not JsonValue pv || !pv.TryGetValue<bool>(out var p) || p);
        if ((string?)a["ifcClass"] is { Length: > 3 } cls) def["ifcClass"] = cls;
        def = Check(def);
        if (Constrains(a)) def = Sketched(def);
        var part = new Entity(ctx.NewId(), TypeClass, ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : fallbackName, new JsonObject { ["def"] = def });
        ctx.Add(part);
        return new JsonObject { ["id"] = part.Id, ["def"] = def.DeepClone() };
    }

    /// <summary>
    /// On a part type: its identity when it is not its own id (docs/plan-parts-editor-window.md §2.6, decision 5297): the GlobalId of the
    /// project part it was made from, carried by its file's <c>key</c>. Never changed by a rename; a copy (Duplicate, Keep both) has its own.
    /// </summary>
    public const string KeyAttr = "partKey";

    /// <summary>A part's identity: the key it came with, else its own GlobalId.</summary>
    public static string KeyOf(Entity type) => type.Str(KeyAttr) is { Length: > 0 } k ? k : type.Id;

    /// <summary>The project's part of a key (its identity), when one has it.</summary>
    public static Entity? OfKey(IModelView m, string? key) =>
        key is { Length: > 0 } ? m.OfClass(TypeClass).FirstOrDefault(e => DefOf(e) != null && KeyOf(e) == key) : null;

    /// <summary>
    /// A part as a file's text: <c>{format, version, lapin, name, key?, def, resources?}</c> (<see cref="LibraryFile"/>), as a .lapinpart,
    /// or as a .lapinfamily for the families' export. With <paramref name="q"/> (the .lapinpart), its <c>key</c> and the resources its
    /// definition names (<see cref="TypePacks.ResourcesOf"/>), read only by the builds that know them.
    /// </summary>
    public static JsonObject FileText(Entity e, string format, int version, string extension, string? source = null, IQueryContext? q = null)
    {
        var def = DefOf(e) ?? throw new CommandException($"„{e.Name}” is a solid drawn from a sketch: only a part of formula bodies goes to a file yet.");
        var payload = new JsonObject { ["name"] = e.Name };
        if (q != null) payload["key"] = KeyOf(e);
        payload["def"] = def.DeepClone();
        if (q != null && TypePacks.ResourcesOf(q, def, x => x.Class == TypeClass) is { } resources) payload["resources"] = resources;
        var o = LibraryFile.Write(LibraryFile.Of(format), payload, source);
        return new JsonObject { ["text"] = o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), ["file"] = e.Name + extension };
    }

    static JsonObject ReadFile(string text) => LibraryFile.Read(text, LibraryFile.Of(FileFormat), Families.FileFormat).Root;

    static string NameIn(JsonObject file) => ((string?)file["name"])?.Trim() is { Length: > 0 } nm ? nm : "Part";

    /// <summary>A file's part as the import preview shows it: new, the same as the project's part of its name, or of the same name (keep both by default).</summary>
    static LibraryMerge.Row Row(IModelView m, JsonObject file)
    {
        var name = NameIn(file);
        // As the one import brings it in: its corners drawn from sketches (audit S6), so a file brought twice is the same part.
        var def = Sketched(Check(file["def"]));
        var (mine, byKey) = Mine(m, file);
        var match = mine is null ? LibraryMerge.Match.New
            : JsonNode.DeepEquals(DefOf(mine), def) && (!byKey || string.Equals(mine.Name, name, StringComparison.OrdinalIgnoreCase)) ? LibraryMerge.Match.Same
            : byKey ? LibraryMerge.Match.Id : LibraryMerge.Match.Name;
        List<string>? differs = null;
        if (match is LibraryMerge.Match.Name or LibraryMerge.Match.Id)
        {
            differs = LibraryMerge.Differs(DefOf(mine!)!, def);
            if (byKey && !string.Equals(mine!.Name, name, StringComparison.OrdinalIgnoreCase)) differs.Insert(0, "name");
        }
        return new LibraryMerge.Row(name, "part", name, match, differs);
    }

    /// <summary>
    /// The project's part a file's part is (decision 5297): the one of its key first, so a part renamed elsewhere is still itself, else
    /// the one of its name. Whether it was found by its key.
    /// </summary>
    static (Entity? Part, bool ByKey) Mine(IModelView m, JsonObject file)
    {
        if (OfKey(m, (string?)file["key"]) is { } k) return (k, true);
        var name = NameIn(file);
        return (m.OfClass(TypeClass).FirstOrDefault(e => DefOf(e) != null && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)), false);
    }

    /// <summary>
    /// A .lapinpart's text (or a .lapinfamily's, which is read as a part) brought in as a part (<c>library.import</c>): one of its
    /// name there, beside it as „Name (2)”. With `choices` ({name: both | update | skip}) or `all`, as every library import
    /// (<see cref="LibraryMerge"/>): the same kept, of the same name kept both, updated in place (its placed parts follow) or skipped.
    /// The resources the file carries (<c>resources</c>: its members' types, layer sets, materials) are merged as Load into project
    /// merges them (<see cref="PartLoad"/>, decision 5341; stage P6): the same reused, a conflict kept as the project's unless
    /// <c>choices</c> says <c>{"type:ref" | "material:name": rename}</c>, the definition naming what the project has.
    /// </summary>
    public static JsonObject Import(ICommandContext ctx, string text, JsonObject? choices, string? all)
    {
        JsonObject file;
        try { file = ReadFile(text); }
        catch (CommandException e) when (!e.Message.Contains("newer", StringComparison.Ordinal)) { throw new CommandException("That is not a part file (.lapinpart or .lapinfamily)."); }
        var row = Row(ctx.Model, file);
        var (mine, byKey) = Mine(ctx.Model, file);
        var taken = ctx.Model.OfClass(TypeClass).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var choice = LibraryMerge.Decide(row, choices, all);
        var tally = new LibraryMerge.Tally();
        var merged = new JsonArray();
        string id;
        switch (choice)
        {
            case LibraryMerge.Same: tally.Kept++; id = mine!.Id; break;
            case LibraryMerge.Skip: tally.Skipped++; id = mine!.Id; break;
            case LibraryMerge.Update:
            {
                // Found by its key under another name: renamed too, when no other part has the name.
                var rename = byKey && !ctx.Model.OfClass(TypeClass).Any(e => e.Id != mine!.Id && string.Equals(e.Name, row.Name, StringComparison.OrdinalIgnoreCase));
                Update(ctx, new JsonObject { ["def"] = WithResources(ctx, file, Sketched(Check(file["def"])), choices, merged), ["name"] = rename ? row.Name : null }, mine!);
                tally.Updated++; id = mine!.Id; break;
            }
            default:
            {
                var name = taken.Contains(row.Name) ? LibraryMerge.FreeName(taken.Contains, row.Name) : row.Name;
                var attrs = new JsonObject { ["def"] = WithResources(ctx, file, Sketched(Check(file["def"])), choices, merged) };
                // Its identity comes with it, unless a part here is that part already (then this one, kept beside it, is another).
                if ((string?)file["key"] is { Length: > 0 } key && OfKey(ctx.Model, key) is null && ctx.Model.Get(key) is null) attrs[KeyAttr] = key;
                var e = new Entity(ctx.NewId(), TypeClass, name, attrs);
                ctx.Add(e);
                tally.Added++;
                if (name != row.Name) tally.Renamed.Add(name);
                id = e.Id;
                break;
            }
        }
        var o = tally.ToJson();
        o["id"] = id;
        o["name"] = ctx.Model.Get(id)!.Name;
        if (merged.Count > 0) o["resources"] = merged;
        return o;
    }

    /// <summary>
    /// The file's resources brought into the project (<see cref="TypePacks.Merge"/>, a project's types' rules: by GlobalId, then by name and
    /// content; a conflict kept as the project's unless chosen), and the definition with its refs mapped to what the project now has.
    /// What became of each is added to <paramref name="told"/> as <c>{class, name, id, status}</c>.
    /// </summary>
    static JsonObject WithResources(ICommandContext ctx, JsonObject file, JsonObject def, JsonObject? choices, JsonArray told)
    {
        if (TypePacks.PackOf(file["resources"]) is not { } pack) return def;
        var (materials, types) = TypePacks.Conflicts(ctx.Model, pack, keepIds: true);
        var (outcomes, _, map, names) = TypePacks.Merge(ctx, pack, PartLoad.ChoicesOf(choices, materials, types));
        foreach (var x in outcomes) told.Add((JsonNode)new JsonObject { ["class"] = x.Class, ["name"] = x.Name, ["id"] = x.Id, ["status"] = x.Status });
        return (JsonObject)TypePacks.MapRefs(def, map, names)!;
    }

    /// <summary>The part and family files as kinds of library file (the one preview and import).</summary>
    public static void RegisterFormats(IModuleRegistry r)
    {
        foreach (var format in new[] { FileFormat, Families.FileFormat })
            r.Service<ILibraryFormat>(new LibraryFormat(LibraryFile.Of(format), (q, text) => [Row(q.Model, ReadFile(text))], (ctx, text, choices, all) => Import(ctx, text, choices, all)));
    }

    /// <summary>
    /// A part's bodies for some values: the editor's preview and the flex ghost. <c>{id, values?}</c> or <c>{def, values?}</c>: with
    /// <c>id</c> a part, its definition with its defaults under the values; with <c>id</c> a placed part, its own values under them
    /// (the given values may also flex a type parameter; derived ones are worked out, never given), the part's own sketches solved
    /// with them. → <c>{ok: true, frame: "part" | "world", bodies: [{name, edges, volume}]}</c>, or <c>{ok: false, reason, bodies: []}</c>
    /// when the values do not build (out of a parameter's bounds, a formula or a sketch that does not solve).
    /// <para><b>Edges</b>: each body's face outlines as segments, every edge <c>[x1, y1, z1, x2, y2, z2]</c> in metres (rounded to
    /// 1e-6), an edge shared by two faces listed once per face. Their frame is the part's own (its origin, x along its width) for a
    /// part or a <c>def</c>; for a placed part they are in the <b>world</b>: its point, height above its storey, rotation and mirror
    /// applied, as its body is built. <c>volume</c> is m³ (in either frame).</para>
    /// </summary>
    public static JsonNode Preview(JsonObject a, IModelView m)
    {
        JsonObject def;
        JsonObject? own = null, follow = null;
        Func<Vec3, Vec3>? place = null;
        if (a["def"] != null) def = Check(a["def"]);
        else if (m.Get((string?)a["id"] ?? "") is { } x && IsInstance(x))
        {
            // The stored definition (not checked again, so the sketches' solves stay cached across a flex).
            def = DefOf(TypeOf(m, x)) ?? throw new CommandException("Its part is gone, or no longer has a definition.");
            own = OwnOf(def, x);
            follow = Followed(m, def, x);
            place = Placing(x, m).Place;
        }
        else def = DefOf(Require(m, (string?)a["id"]))!;
        List<(string Name, string? Material, Solid Solid, bool Cutter, bool Driving)> bodies;
        try { bodies = AllBodies(def, Values(def, own, a["values"] as JsonObject, follow)); }
        catch (CommandException ex)
        {
            return new JsonObject { ["ok"] = false, ["reason"] = ex.Message, ["bodies"] = new JsonArray() };
        }
        var to = place ?? (v => v);
        static JsonNode Edge(Vec3 p, Vec3 q) => new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6), Math.Round(p.Z, 6), Math.Round(q.X, 6), Math.Round(q.Y, 6), Math.Round(q.Z, 6));
        return new JsonObject
        {
            ["ok"] = true,
            ["frame"] = place != null ? "world" : "part",
            ["bodies"] = new JsonArray(bodies.Select(b => (JsonNode)new JsonObject
            {
                ["name"] = b.Name,
                // A cutter (decision 1233): drawn as one, not counted in the part's volume.
                ["cutter"] = b.Cutter ? true : null,
                // A driving body (decision 3180): a reference drawn as a ghost, not counted in the part's volume.
                ["driving"] = b.Driving ? true : null,
                ["edges"] = new JsonArray(b.Solid.Faces.SelectMany(f => f.Outer.Select((v, k) => (v, w: f.Outer[(k + 1) % f.Outer.Length])))
                    .Select(e => Edge(to(b.Solid.Vertices[e.v]), to(b.Solid.Vertices[e.w]))).ToArray()),
                ["volume"] = Math.Round(Measure.Volume(b.Solid), 9),
            }).ToArray()),
        };
    }

    // ------------------------------------------------------------ the part's tree

    static JsonArray V(Vec3 v) => new(Math.Round(v.X, 9), Math.Round(v.Y, 9), Math.Round(v.Z, 9));
    static JsonObject FrameJson(Vec3 origin, Vec3 right, Vec3 up, Vec3 normal) =>
        new() { ["origin"] = V(origin), ["right"] = V(right), ["up"] = V(up), ["normal"] = V(normal) };

    /// <summary>
    /// A part's own sketch as stored (solved with the part's defaults): its shapes (with <c>inProfile</c>, <c>inLoop</c>), constraints
    /// resolved on them, how it stands for the defaults, and its frame with the defaults' offset. The same as <paramref name="described"/>
    /// when the instance's values are the defaults for everything the sketch names.
    /// </summary>
    static JsonObject StoredSketch(JsonObject def, JsonObject sk, JsonObject described, Dictionary<string, double> values, Func<Vec3, Vec3> place, Func<Vec3, Vec3> dir)
    {
        var defaults = Values(def, null);
        var o = new JsonObject();
        if (values.Count == defaults.Count && defaults.All(kv => values.TryGetValue(kv.Key, out var v) && v == kv.Value))
        {
            foreach (var key in new[] { "shapes", "constraints", "constraintCount", "status", "dof", "freeShapes", "redundant", "conflicting", "problem", "frame" })
                if (described[key] is { } n) o[key] = n.DeepClone();
            return o;
        }
        foreach (var (key, val) in PartSketches.Describe(sk, defaults)) o[key] = val?.DeepClone();
        PartSketches.Annotate(def, sk, o);
        o.Remove("bodies");
        var (u, v, n2) = Frame(PartPlanes.Kind(def, (string?)sk["plane"]));
        Vec3 off = default;
        try { off = PartPlanes.Place(def, sk, defaults, "offset").Off; }
        catch (CommandException) { }
        o["frame"] = FrameJson(place(off), dir(u), dir(v), dir(n2));
        return o;
    }

    /// <summary>
    /// What the edit mode shows of a Studio solid (docs/plan-studio-parametric.md §3.2): its part, the origin planes, the sketches,
    /// the steps and the parameters. A solid drawn from a sketch: its drafted profile, path, rail… as sketches, its operation and
    /// Studio steps as steps, no parameters yet. A placed part: each body's outline a sketch on its origin plane and a step, the
    /// definition's parameters with the instance's values.
    /// </summary>
    public static JsonObject Tree(IModelView m, IServices? services, Entity e)
    {
        var type = TypeOf(m, e);
        var sketches = new JsonArray();
        var steps = new JsonArray();
        var ps = new JsonArray();
        var k = 0;
        if (IsInstance(e))
        {
            var def = DefOf(type);
            // Never throws: a value that does not hold shows its problem on its parameter.
            var resolved = def != null ? PartParams.Resolve(def, OwnOf(def, e), null, Followed(m, def, e)) : null;
            var values = resolved?.Numbers ?? [];
            var (place, dir, _) = Placing(e, m);
            // The part's own sketches (§9 point 2): solved with this instance's values, their constraints and how they stand. Their
            // shapes are (u, v) on the sketch's plane; the frame takes them to the world, origin + u·right + v·up (place is affine,
            // dir its linear part, so place(off + u·U + v·V) = place(off) + u·dir(U) + v·dir(V)).
            foreach (var sk in (def != null ? PartSketches.SketchesOf(def) : []).OfType<JsonObject>())
            {
                var plane = (string?)sk["plane"] ?? "xy";
                var (u, v, n) = Frame(def != null && PartPlanes.Accepts(def, plane) ? PartPlanes.Kind(def, plane) : "xy");
                Vec3 off = default;
                try { off = PartPlanes.Place(def, sk, values, "offset").Off; }
                catch (CommandException) { }
                var o = new JsonObject
                {
                    ["id"] = (string?)sk["id"], ["name"] = (string?)sk["name"], ["plane"] = plane, ["local"] = true, ["shapeIds"] = new JsonArray(),
                    ["frame"] = FrameJson(place(off), dir(u), dir(v), dir(n)),
                };
                if (sk["offset"] is { } given) o["offset"] = given.DeepClone();
                // On one of the part's own planes (P2): the origin plane it is parallel to, for the offset's axis.
                if (!Planes.Contains(plane)) o["planeKind"] = def != null && PartPlanes.Accepts(def, plane) ? PartPlanes.Kind(def, plane) : "xy";
                foreach (var (key, val) in PartSketches.Describe(sk, values)) o[key] = val?.DeepClone();
                // The bodies drawn from it, and on each shape whether it is in their outlines (inProfile) or in any closed one (inLoop).
                PartSketches.Annotate(def!, sk, o);
                // The sketch as the part stores it, solved with the defaults: what editing the sketch edits (the definition), so the
                // sketch editor draws and sends these, its dimensions showing the defaults; `shapes` above stay this object's.
                o["stored"] = StoredSketch(def!, sk, o, values, place, dir);
                sketches.Add((JsonNode)o);
            }
            var i = 0;
            foreach (var b in (def?["bodies"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var name = BodyName(b, ++i);
                if ((string?)b["sketch"] is var bodySketch && (bodySketch != null || PartSubD.Is(b) || PartPanels.Is(b) || PartMesh.Is(b) || PartPrimitives.Is(b)))
                {
                    var made = new JsonObject { ["index"] = k++, ["kind"] = (string?)b["op"] ?? "extrude", ["label"] = name, ["sketch"] = bodySketch, ["body"] = BodyJson(b, name) };
                    if (b["when"] is { } bw)
                    {
                        made["when"] = bw.DeepClone();
                        try { if (Eval(bw, values, name) == 0) made["suppressed"] = true; } catch (CommandException) { }
                    }
                    steps.Add((JsonNode)made);
                    continue;
                }
                var plane = (string?)b["plane"] ?? "xy";
                var (u, v, n) = Frame(def != null && PartPlanes.Accepts(def, plane) ? PartPlanes.Kind(def, plane) : "xy");
                Vec3 off = default;
                try { off = PartPlanes.Place(def, b, values, name).Off; }
                catch (CommandException) { }
                sketches.Add((JsonNode)new JsonObject
                {
                    ["id"] = $"body:{i}", ["name"] = name, ["plane"] = plane, ["shapeIds"] = new JsonArray(),
                    ["points"] = b["points"]?.DeepClone(), ["frame"] = FrameJson(place(off), dir(u), dir(v), dir(n)),
                    // A body's corners stay formulas until studio.constrainPart makes them a sketch of the part's own with distanceX/Y
                    // constraints (PartSketches): every corner given, nothing left free.
                    ["constraintCount"] = 0, ["constraints"] = new JsonArray(), ["status"] = "solved", ["dof"] = 0,
                });
                var step = new JsonObject { ["index"] = k++, ["kind"] = "extrude", ["label"] = name, ["sketch"] = $"body:{i}", ["body"] = BodyJson(b, name) };
                if (b["when"] is { } when)
                {
                    step["when"] = when.DeepClone();
                    try { if (Eval(when, values, name) == 0) step["suppressed"] = true; } catch (CommandException) { }
                }
                steps.Add((JsonNode)step);
            }
            // The part's own steps (every placed part's), their numbers as stored: a number or a formula.
            var own = 0;
            foreach (var feature in (def?["features"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var label = Features.Label(feature);
                try { label = Features.Label(PartBodies.Evaluated(feature, values, null, "Step")); } catch (CommandException) { }
                var data = (JsonObject)feature.DeepClone();
                data.Remove("anchors");
                var step = new JsonObject { ["index"] = k++, ["kind"] = (string?)feature["op"], ["label"] = label, ["partFeature"] = own++, ["data"] = data };
                if (Features.Off(feature)) step["suppressed"] = true;
                steps.Add((JsonNode)step);
            }
            var defaults = def != null ? PartParams.Resolve(def, null) : null;
            foreach (var p in def != null ? Params(def) : [])
            {
                var derived = PartParams.IsDerived(p.Source);
                var text = p.Kind == "text";
                var shown = PartParams.ValueJson(p.Source, resolved!);
                var o = new JsonObject
                {
                    ["key"] = p.Key, ["label"] = p.Label, ["kind"] = p.Kind,
                    // A derived parameter's default: its formula worked out with the defaults.
                    ["default"] = text ? p.Source["default"]?.DeepClone() ?? "" : derived ? (defaults!.Numbers.TryGetValue(p.Key, out var dv) ? Math.Round(dv, 9) : null) : p.Default,
                    ["value"] = shown["value"]?.DeepClone() ?? (text ? null : p.Default),
                    // Every parameter of a light family was an instance's own and shown: so they stay unless the table says otherwise.
                    ["instance"] = Flag(p.Source["instance"]) ?? true, ["published"] = Flag(p.Source["published"]) ?? true,
                    ["derived"] = derived, ["source"] = shown["source"]?.DeepClone(),
                };
                if (PartParams.FormulaOf(p.Source) is { } formula) o["formula"] = formula;
                foreach (var bound in new[] { "min", "max" }) if (Num(p.Source[bound]) is { } bv) o[bound] = bv;
                foreach (var t in new[] { "unit", "group", "description" }) if ((string?)p.Source[t] is { } s) o[t] = s;
                if (PartParams.MeasureOf(p.Source) is { } measure) o["measure"] = measure;
                if (PartParams.Follows(p.Source)) o["follows"] = true;
                if (shown["problem"] is { } problem) o["problem"] = problem.DeepClone();
                ps.Add((JsonNode)o);
            }
        }
        else if (e.Str("operation") is { } op)
        {
            // A box's bottom or top: its box's sketch.
            var source = op == Thick.BoxSlab ? m.Get(e.Str("box") ?? "") ?? e : e;
            var roles = new List<(string Role, string Id)>();
            foreach (var key in new[] { "profile", "guide", "endProfile", "rail" }) if (source.Str(key) is { } id) roles.Add((key, id));
            foreach (var id in (source.Attrs["profiles"] as JsonArray)?.Select(x => (string?)x).OfType<string>() ?? []) roles.Add(("profiles", id));
            foreach (var (role, id) in roles.DistinctBy(r => r.Id))
            {
                var draft = m.Get(id);
                var o = new JsonObject { ["id"] = id, ["role"] = role };
                var shapeIds = new List<string> { id };
                if (draft != null)
                {
                    if (role is "profile" or "endProfile" or "profiles" && Sketches.OutlineOf(m, draft) is { } outline) shapeIds = [.. outline.Ids];
                    if (role == "profile") shapeIds.AddRange(Sketches.HoleOutlines(m, draft, [draft.Id]).SelectMany(h => h.Ids));
                    var view = Views.Find(m, draft.Str("viewId") ?? "");
                    o["viewId"] = view?.Id;
                    o["plane"] = view?.Str("kind") ?? "plan";
                    if (view != null && Sketches.PlaneOf(m, view, services, Sketches.MidX(Drafts.ShapeOf(draft))) is { } sp) o["frame"] = FrameJson(sp.Origin, sp.Right, sp.Up, sp.Normal);
                }
                else o["missing"] = true;
                o["shapeIds"] = new JsonArray(shapeIds.Distinct().Select(x => (JsonNode)x).ToArray());
                // Its constraints (stage C0), resolved for the edit mode's glyphs.
                var constraints = draft?.Str("viewId") is { } vid ? SketchConstraints.Touching(m, vid, shapeIds) : [];
                o["constraintCount"] = constraints.Count;
                o["constraints"] = constraints;
                // How it stands (C1): derived on every ask, for the degrees-of-freedom chip.
                if (draft?.Str("viewId") is { } sv && SketchConstraints.StatusOf(m, sv, shapeIds) is { } st)
                {
                    o["status"] = st["status"]?.DeepClone();
                    o["dof"] = st["dof"]?.DeepClone();
                }
                sketches.Add((JsonNode)o);
            }
            steps.Add((JsonNode)new JsonObject { ["index"] = k++, ["kind"] = op, ["label"] = OperationLabel(op) });
        }
        // Studio's steps, after the operation or the bodies.
        var f = 0;
        foreach (var feature in (e.Attrs["features"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var step = new JsonObject { ["index"] = k++, ["kind"] = (string?)feature["op"] ?? "step", ["label"] = Features.Label(feature), ["feature"] = f++ };
            if (Features.Off(feature)) step["suppressed"] = true;
            steps.Add((JsonNode)step);
        }
        var tree = new JsonObject
        {
            ["id"] = e.Id, ["name"] = type?.Name ?? e.Name, ["kind"] = IsInstance(e) ? "formula" : "recipe",
            ["planes"] = new JsonArray(Planes.Select(p => (JsonNode)p).ToArray()),
            ["sketches"] = sketches, ["steps"] = steps, ["params"] = ps,
        };
        if (type != null) tree["partTypeId"] = type.Id;
        if (IsInstance(e))
        {
            // The part's own reference planes (the Parts editor window's P2), where they stand for this object's values.
            if (DefOf(type) is { } withPlanes && PartPlanes.PlanesOf(withPlanes).Count > 0)
                tree["partPlanes"] = PartPlanes.Describe(withPlanes, PartParams.Resolve(withPlanes, OwnOf(withPlanes, e), null, Followed(m, withPlanes, e)).Numbers);
            tree["sizes"] = DefOf(type)?["sizes"]?.DeepClone() ?? new JsonArray();
            if (e.Str("size") is { } size) tree["size"] = size;
            if (e.Bool(PartEditor.Temporary)) tree["temporary"] = true;
        }
        // The native elements it holds (audit S6).
        if (IsInstance(e) && PartMembers.HasMembers(DefOf(type))) tree["members"] = PartMembers.Tree(e, DefOf(type));
        return tree;
    }

    /// <summary>What makes a body, as its form shows it: the fields its definition has, its outline's corners aside.</summary>
    static JsonObject BodyJson(JsonObject b, string name)
    {
        var o = new JsonObject { ["name"] = name, ["op"] = (string?)b["op"] ?? "extrude", ["mode"] = (string?)b["mode"] ?? "new" };
        foreach (var key in (string[])["of", "depth", "symmetric", "axis", "axisAt", "axisDir", "twistAbout", "path", "profiles", "shape", "material", "when", "smooth", "match", "offset", "origin", "rotate", "scale", "steps", "stretch", "side", "levels", .. PartPanels.Keys, StudioBoards.GrainKey, StudioBoards.PartTypeKey, .. PartBodies.BodyNumbers]) if (b[key] is { } v) o[key] = v.DeepClone();
        if (b["sketch"] != null && b["holes"] is { } holes) o["holes"] = holes.DeepClone();
        return o;
    }

    static string OperationLabel(string op) => op switch
    {
        "followMe" => "Follow Me",
        Thick.Wall => "Wall strip",
        Thick.BoxSlab => "Box bottom or top",
        "body" => "Body",
        "prism" => "Push/pull on a face",
        _ => char.ToUpperInvariant(op[0]) + op[1..],
    };

    /// <summary>A part's bodies for another module (an MEP device type's body, decision 2324), at its defaults.</summary>
    sealed class Shared : IPartBodies
    {
        public IReadOnlyList<(string Name, string? Material, Solid Solid)>? Bodies(IModelView model, string partId, IServices? services)
        {
            if (model.Get(partId) is not { Class: TypeClass } t || DefOf(t) is not { } def) return null;
            PartBodies.Use(services);
            try { return Parts.Bodies(def, Values(def, null)); }
            catch (CommandException) { return null; }
        }

        public IReadOnlyList<(string Name, string? Material, Solid Solid)> BodiesOf(JsonObject def, JsonObject? values, IServices? services)
        {
            PartBodies.Use(services);
            return Parts.Bodies(def, Values(def, values));
        }

        public JsonObject Check(JsonNode? def) => Parts.Check(def);

        public IReadOnlyDictionary<string, double> ValuesOf(JsonObject def, JsonObject? values) => Values(def, values);
    }

    public static void Register(IModuleRegistry r)
    {
        PartBodySource.Current = new Shared();
        // Every part type of the project: the formula ones with their definition, the plain solid types without.
        r.Query("parts", (q, _) => new JsonObject
        {
            ["parts"] = new JsonArray(q.Model.OfClass(TypeClass).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Select(e => (JsonNode)new JsonObject
            {
                ["id"] = e.Id, ["name"] = e.Name, ["description"] = e.Str("description"), ["def"] = DefOf(e)?.DeepClone(), ["uses"] = Uses(q.Model, e),
            }).ToArray()),
        });
        r.Query("partPreview", (q, a) => { PartBodies.Use(q.Services); return Preview(a, q.Model); });
        r.Query("partTree", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") is { } x && x.Str("operation") != null ? x : throw new CommandException("Not a Studio solid or a placed part.");
            return Tree(q.Model, q.Services, e);
        });
        r.Command("createPart", "New part", (ctx, a) => Create(ctx, a, "Part"));
        r.Command("updatePart", "Change part", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"], withDef: false);
            // A key the part already had is kept (a part of another build); a new one nobody reads is refused (the Trei Ierarhi finding 12).
            if (a["def"] != null) PartKeys.Refuse(a["def"], DefOf(e));
            return Update(ctx, a, e);
        });
        // catalogue replaceWith: another part's id: the part's objects are of that one then (their ids kept), and what named it (a device type drawn with it) names that one; without it, a part in use is refused.
        // catalogue description: The part's IFC class and predefined type (the Parts editor window's P5): {id (the part or one of its placed parts), ifcClass?, predefinedType?}, one undo step; its placed parts follow, and a predefined type the new class does not have is dropped ({dropped}).
        r.Command("setPartClass", "Part class", (ctx, a) => SetClass(ctx, a));
        // catalogue description: What the Parts editor shows with nothing selected: {id (the part or a placed part)} → {ifcClass, predefinedType, predefinedTypes, category}; the category follows the class.
        r.Query("partClass", (q, a) => ClassInfo(q.Model, a));
        r.Command("deletePart", "Delete part", (ctx, a) => Delete(ctx, Require(ctx.Model, (string?)a["id"], withDef: false), (string?)a["replaceWith"] is { Length: > 0 } w ? w : null));
        // Every part nothing uses (no object of it, nothing naming it), taken out at once: {removed: [names]}.
        r.Command("purgeParts", "Purge unused parts", (ctx, _) => Purge(ctx));
        // A part placed: {typeId, storeyId, at: [x, y], z?, rotation?, mirror?, values?}.
        // into: a placed part's id, or "auto": the part placed is inserted into that one's assembly, or the one its point falls in
        // (decision 1233: a shelf's pin holes clicked into a carcass, as a door is clicked into its wall); none there, it stands alone.
        // with: [{typeId, values?}], parts placed with it and inserted into it in the same step (a carcass with its adjustable shelf).
        r.Command("placePart", "Place part", PlaceInto);
        // {key} or {keys}: Lapin's own parts (BuiltinParts) in the project, the ones added before or new; their ids.
        r.Command("addBuiltinPart", "Add Lapin's part", (ctx, a) =>
        {
            var keys = a["keys"] is JsonArray ks ? ks.Select(x => (string?)x).OfType<string>().ToList() : [(string?)a["key"] ?? ""];
            return new JsonObject { ["ids"] = new JsonArray([.. BuiltinParts.Add(ctx, keys).Select(x => (JsonNode)x)]) };
        });
        r.Command("setPartValues", "Part values", SetValues);
        r.Service<IDrivenElements>(new OwnValues());
        r.Command("partFromSketch", "Part from sketch", (ctx, a) => FromSketch(ctx, a, "Part"));
        r.Query("exportPart", (q, a) => FileText(Require(q.Model, (string?)a["id"], withDef: false), FileFormat, FileVersion, FileExtension, LibraryFile.SourceOf(q.Model), q));
        RegisterFormats(r);
        // Its old name, kept for one release (the command triage of 24.12.2026): library.import reads every library file.
        r.Alias("importPart", "library.import");
        // A part's own sketches: the conversion of formula corners and their editing (§9 point 2).
        PartSketches.Register(r);
        PartEditor.Register(r);
        // The Parts editor window's Load into project (docs/plan-parts-editor-window.md §5, stage P1).
        PartLoad.Register(r);
        PartFlex.Register(r);
        PartPlanes.Register(r);
        PartPlaneViews.Register(r);
        PartSubD.Register(r);
        PartPrimitives.Register(r);
        PartPanels.Register(r);
        PartSculptural.Register(r);
        // The parameter table (P1).
        PartParams.Register(r);
    }

    /// <summary>
    /// <c>studio.placePart</c>: the part placed; with <c>into</c> (a placed part's id, or <c>"auto"</c>: the one its point falls in) put
    /// into that one's assembly (decision 1233: a shelf's pin holes clicked into a carcass, as a door is clicked into its wall; none
    /// there, it stands alone); with <c>with</c> ([{typeId, values?}]) parts placed with it and inserted into it. One undo step.
    /// </summary>
    static JsonNode? PlaceInto(ICommandContext ctx, JsonObject a)
    {
        var placed = (JsonObject)Place(ctx, a, Require(ctx.Model, (string?)a["typeId"]))!;
        var id = (string)placed["id"]!;
        if ((string?)a["into"] is { Length: > 0 } into)
        {
            var host = into == "auto"
                ? Cutters.HostAt(ctx, Spatial.StoreyOf(ctx.Model, id)!.Id, Args.Point(a["at"], "where it stands"), id)
                : ctx.Model.Get(into) ?? throw new CommandException("There is no such part to insert into.");
            if (host != null)
            {
                var inserted = Cutters.InsertInto(ctx, id, host.Id);
                placed["hostId"] = inserted["hostId"]?.DeepClone();
                placed["groupId"] = inserted["groupId"]?.DeepClone();
            }
        }
        if (a["with"] is JsonArray with && with.Count > 0)
        {
            var ids = new JsonArray();
            foreach (var w in with.OfType<JsonObject>())
            {
                var one = new JsonObject { ["typeId"] = (string?)w["typeId"], ["storeyId"] = Spatial.StoreyOf(ctx.Model, id)?.Id, ["at"] = a["at"]?.DeepClone() };
                if (w["values"] is JsonObject wv) one["values"] = wv.DeepClone();
                var withId = (string)((JsonObject)Place(ctx, one, Require(ctx.Model, (string?)w["typeId"]))!)["id"]!;
                var inserted = Cutters.InsertInto(ctx, withId, id);
                placed["groupId"] = inserted["groupId"]?.DeepClone();
                ids.Add((JsonNode)withId);
            }
            placed["with"] = ids;
        }
        return placed;
    }

    // The shared bodies' cache (declared here, after the commands, so the catalogue's reading of this file finds the commands' class).

    sealed class BodyCache
    {
        public string? Hash;
        /// <summary>The names the bodies and sketches read (their corners, depths, conditions, offsets, constraints): values outside them build the same body.</summary>
        public HashSet<string>? Names;
        public readonly Dictionary<string, BodySet> By = [];
        public readonly Queue<string> Order = new();
        public int Builds;
    }

    /// <summary>
    /// One set of values' bodies in the part's own frame, built once on first ask (a failure kept as its reason), with the
    /// geometry parts made of them (by the materials' colours as they stand) and their mirror image, made when first asked.
    /// </summary>
    internal sealed class BodySet(string key, Func<(List<(string Name, string? Material, Solid Solid, bool Cutter, bool Driving)>? Bodies, string? Error, List<string> Problems)> build)
    {
        readonly Lazy<(List<(string Name, string? Material, Solid Solid, bool Cutter, bool Driving)>? Bodies, string? Error, List<string> Problems)> _built = new(build, LazyThreadSafetyMode.ExecutionAndPublication);
        readonly Dictionary<(bool Mirror, string? Over, string? Fallback), (string Signature, IReadOnlyList<GeometryPart> Parts)> _local = [];

        public string Key { get; } = key;
        public string? Error => _built.Value.Error;
        /// <summary>The steps that could not be done with these values, each with why.</summary>
        public IReadOnlyList<string> Problems => _built.Value.Problems;

        /// <summary>
        /// The shared body's key: turned over, and in the material the placed part gives every body (<paramref name="over"/>), else
        /// with its type's for the bodies without one (<paramref name="fallback"/>; forum topic 60).
        /// </summary>
        public string KeyOf(bool mirror, string? over = null, string? fallback = null) =>
            (mirror ? Key + ":m" : Key) + (over != null ? "@" + over : fallback != null ? "~" + fallback : "");

        /// <summary>
        /// The bodies as geometry parts in the part's frame (turned over when mirrored): the same list for as long as the materials
        /// are. Each in its own material (a name of the project's), unless <paramref name="over"/> (a material id) takes them all;
        /// one without takes <paramref name="fallback"/>.
        /// </summary>
        public IReadOnlyList<GeometryPart> Local(IModelView m, bool mirror, string? over = null, string? fallback = null)
        {
            var bodies = _built.Value.Bodies ?? [];
            Entity? Id(string? id) => id != null && m.Get(id) is { Class: IfcClass.Material } x ? x : null;
            var (overMat, fallbackMat) = (Id(over), Id(fallback));
            // A body's material: an id of the project's, or its name (PR 279).
            var mats = bodies.Select(b => overMat ?? (b.Material != null ? Id(b.Material) ?? Materials.Find(m, b.Material) : null) ?? fallbackMat).ToList();
            var signature = string.Join("|", mats.Select(x => x == null ? "" : x.Id + "=" + x.Str("color")));
            lock (this)
            {
                if (_local.TryGetValue((mirror, over, fallback), out var k) && k.Signature == signature) return k.Parts;
                // A cutter body (decision 1233) keyed apart: the placed part draws it as a ghost and its assembly's other parts take it away.
                var parts = bodies.Select((b, i) => new GeometryPart(b.Name, mats[i]?.Str("color") ?? "#b9b2a6", mirror ? Mirrored(b.Solid) : b.Solid, mats[i]?.Id, (b.Cutter ? Cutters.KeyPrefix : b.Driving ? PartPanels.KeyPrefix : "part:") + b.Name) { Smooth = SmoothBodies.Is(b.Solid) }).ToList();
                _local[(mirror, over, fallback)] = (signature, parts);
                return parts;
            }
        }
    }

    /// <summary>A parameter of a definition as read (declared last, so the catalogue's reading of this file finds the commands' class).</summary>
    sealed record Param(string Key, string Label, string Kind, double Default, JsonObject Source);
}

/// <summary>
/// The light families of decision 515 made parts (docs/plan-studio-parametric.md §9): a saved <c>LapinFamily</c> becomes a
/// <c>LapinSolidType</c> with the same id, name and definition; each <c>LapinFamilyInstance</c> a placed part (a proxy Studio
/// solid of <c>operation: "part"</c>) with the same id, point, height, rotation, mirror, values and class, typed by its part through
/// one <c>IfcRelDefinesByType</c> per part (its GlobalId derived from the part's, so opening twice gives the same one).
/// </summary>
public sealed class FamilyPartUpgrade : IProjectUpgrade
{
    public const string OldClass = "LapinFamily";
    public const string OldInstanceClass = "LapinFamilyInstance";

    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (!entities.Any(e => e.Class is OldClass or OldInstanceClass)) return (entities, relations);
        var families = entities.Where(e => e.Class == OldClass).Select(e => e.Id).ToHashSet();
        var typed = new Dictionary<string, List<string>>();
        var es = entities.Select(e =>
        {
            if (e.Class == OldClass) return new Entity(e.Id, Parts.TypeClass, e.Name, e.CloneAttrs(), e.PredefinedType);
            if (e.Class != OldInstanceClass) return e;
            var attrs = e.CloneAttrs();
            var family = e.Str("familyId");
            attrs.Remove("familyId");
            attrs["operation"] = Parts.Operation;
            if (attrs["exportAs"] is JsonValue x && x.TryGetValue<string>(out var cls) && cls == Parts.InstanceClass) attrs.Remove("exportAs");
            if (family != null && families.Contains(family)) (typed.TryGetValue(family, out var l) ? l : typed[family] = []).Add(e.Id);
            return new Entity(e.Id, Parts.InstanceClass, e.Name, attrs, e.PredefinedType);
        }).ToList();
        var rs = relations.ToList();
        foreach (var (family, ids) in typed)
            rs.Add(new Relation(GlobalId.FromGuid(new Guid(Md5.HashData(Encoding.UTF8.GetBytes("lapin-family-part:" + family)))), IfcClass.RelDefinesByType, family, ids));
        return (es, rs);
    }
}

/// <summary>
/// Saved parts (and the families they were) made editable in the part editor (audit S6): every body of formula corners drawn from a
/// sketch of the part's own, its corners driving distanceX and distanceY dimensions with their formulas (<see cref="Parts.Sketched"/>):
/// the same bodies, volumes, parameters, ids and placed parts. A part whose defaults do not build is left as it was.
/// </summary>
public sealed class PartSketchUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (!entities.Any(e => e.Class == Parts.TypeClass && Parts.DefOf(e) is { } d && (d["bodies"] as JsonArray ?? []).OfType<JsonObject>().Any(b => b["sketch"] == null && b["points"] is JsonArray)))
            return (entities, relations);
        var es = entities.Select(e =>
        {
            if (e.Class != Parts.TypeClass || Parts.DefOf(e) is not { } def) return e;
            var made = Parts.Sketched(def);
            if (ReferenceEquals(made, def)) return e;
            var attrs = e.CloneAttrs();
            attrs["def"] = made;
            return e.With(attrs: attrs);
        }).ToList();
        return (es, relations);
    }
}

/// <summary>
/// A placed part's frame (decision 579): its own axes as it is placed, from its point (<c>at</c>, <c>z</c> over its storey),
/// x turned by its <c>rotation</c> (and turned over when mirrored), z up: a part's drawings show it in the axes it was made in.
/// </summary>
sealed class PartFrames : IElementFrames
{
    public (Vec3 Origin, Vec3 X, Vec3 Z)? AxesOf(IModelView m, Entity e)
    {
        if (!Parts.IsInstance(e) || !StudioModule.Classes.Contains(e.Class) && e.Str("exportAs") == null) return null;
        if (Parts.TiltOf(e) != null)
        {
            // A tilted part (contract 1.5): its own axes as placed.
            var (place, dir, _) = Parts.Placing(e, m);
            return (place(Vec3.Zero), dir(new Vec3(1, 0, 0)), dir(Vec3.UnitZ));
        }
        var at = Args.TryPoint(e.Attrs["at"]) ?? default;
        var z = Spatial.Elevation(m, e) + e.Num("z");
        var r = e.Num("rotation") * Math.PI / 180;
        var x = new Vec3(Math.Cos(r), Math.Sin(r), 0);
        return (new Vec3(at.X, at.Y, z), e.Bool("mirror") ? -x : x, Vec3.UnitZ);
    }
}
