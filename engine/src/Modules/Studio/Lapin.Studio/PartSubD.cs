using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A part's free-form bodies (decision 1104): <c>{name, op: "subd", cage: {points, faces, creases}, stretch?, thickness?, side?,
/// levels?, symmetry?, offset?}</c>, a SubD solid's cage in the part's frame. Its shape follows the part's parameters two ways:
/// <list type="bullet">
/// <item><c>stretch: [x, y, z]</c>, each null or <c>{by, from}</c>: that way the whole cage grows as the formula <c>by</c> does over
/// <c>from</c>, what it was when the cage was shaped;</item>
/// <item>a coordinate of a cage point that is a formula (<c>"W / 2"</c>): the point stands there whatever the cage does.</item>
/// </list>
/// The cage is edited on a placed part with a SubD solid's own commands (<c>{id, body}</c>, <see cref="StudioModule.CageTarget"/>);
/// a coordinate held by a formula stays held. A body has its thickness when its cage is open.
/// </summary>
internal static class PartSubD
{
    public const string Op = "subd";

    static readonly string[] Axes = ["width", "depth", "height"];

    internal static bool Is(JsonObject b) => (string?)b["op"] == Op;

    static double Scale(JsonObject b, int axis, IReadOnlyDictionary<string, double> values, string name)
    {
        if ((b["stretch"] as JsonArray)?.ElementAtOrDefault(axis) is not JsonObject s) return 1;
        var by = Parts.Eval(s["by"], values, $"{name}'s {Axes[axis]}");
        return by > 1e-9 && Json.Number(s["from"]) is > 1e-9 and var from ? by / from : throw new CommandException($"{name}'s {Axes[axis]} is more than 0.");
    }

    static string? FormulaOf(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    static double At(Vec3 p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;

    /// <summary>The cage for some values: explicit {points, faces, creases} or a starter primitive ("sphere", "torus", "tube").</summary>
    internal static SubDCage Cage(JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        if ((string?)b["primitive"] is { Length: > 0 } prim)
            return PrimitiveCage(prim, b, values, name);
        var cage = b["cage"] as JsonObject;
        var cells = (cage?["points"] as JsonArray ?? []).OfType<JsonArray>().ToList();
        if (cells.Count == 0 || cells.Any(c => c.Count != 3)) throw new CommandException($"{name} has no cage.");
        double[] k = [Scale(b, 0, values, name), Scale(b, 1, values, name), Scale(b, 2, values, name)];
        double C(JsonArray c, int i) => FormulaOf(c[i]) != null ? Parts.Eval(c[i], values, $"{name}'s cage") : (Json.Number(c[i]) ?? 0) * k[i];
        // The faces and creases read as a SubD solid's, the points worked out.
        var plain = new JsonObject
        {
            ["points"] = new JsonArray([.. cells.Select(c => (JsonNode)new JsonArray(C(c, 0), C(c, 1), C(c, 2)))]),
            ["faces"] = cage!["faces"]?.DeepClone(), ["creases"] = cage["creases"]?.DeepClone(),
        };
        return StudioModule.CageOf(plain) ?? throw new CommandException($"{name}'s cage does not read.");
    }

    static SubDOptions Options(JsonObject b, IReadOnlyDictionary<string, double> values, string name) => new(
        MaxLevel: Json.Number(b["levels"]) is { } l ? Math.Clamp((int)Math.Round(l), 1, SubD.MaxLevels) : SubD.DefaultLevels,
        Thickness: b["thickness"] == null ? 0 : Math.Max(0, Parts.Eval(b["thickness"], values, $"{name}'s thickness")),
        Side: StudioModule.SideOf((string?)b["side"]));

    static SubDResult Made(JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var (cage, options) = (Cage(b, values, name), Options(b, values, name));
        if (!cage.IsClosed && options.Thickness <= 0) return new SubDResult(null, 0, double.NaN, false, "Its cage is open: give it a thickness.");
        return Subdivided(cage, options);
    }

    const int Kept = 64;
    static readonly Dictionary<string, SubDResult> Results = [];
    static readonly Queue<string> Order = new();

    /// <summary>A cage subdivided, the last ones kept: checking a part, its sizes and its objects builds the same one over and over.</summary>
    static SubDResult Subdivided(SubDCage cage, SubDOptions options)
    {
        var key = $"{options.MaxLevel}|{options.Thickness:R}|{options.Side}|{StudioModule.CageJson(cage).ToJsonString()}";
        lock (Results) if (Results.TryGetValue(key, out var hit)) return hit;
        var made = SubD.Build(cage, options, "part");
        lock (Results)
        {
            if (Results.TryAdd(key, made)) Order.Enqueue(key);
            while (Order.Count > Kept) Results.Remove(Order.Dequeue());
        }
        return made;
    }

    internal static Solid Build(JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        var r = Made(b, values, name);
        var solid = r.Solid ?? throw new CommandException($"{name}: {r.Problem ?? "its cage could not be subdivided."}");
        var off = Parts.Offset(b["offset"], values, name);
        return off == Vec3.Zero ? solid : SolidBuilder.Transform(solid, p => p + off);
    }

    static SubDCage PrimitiveCage(string prim, JsonObject b, IReadOnlyDictionary<string, double> values, string name)
    {
        double Num(string key, double fallback) => b[key] == null ? fallback : Parts.Eval(b[key], values, $"{name}'s {key}");
        Vec3 Center() => b["center"] is JsonArray ca && ca.Count == 3
            ? new Vec3(Parts.Eval(ca[0], values, $"{name}'s center"), Parts.Eval(ca[1], values, $"{name}'s center"), Parts.Eval(ca[2], values, $"{name}'s center"))
            : default;

        switch (prim.ToLowerInvariant())
        {
            case "sphere":
            {
                var c = Center();
                var r = Num("radius", 0.5);
                var rx = Num("rx", r); var ry = Num("ry", r); var rz = Num("rz", r);
                var pts = new JsonArray(
                    new JsonArray(c.X - rx, c.Y - ry, c.Z - rz), new JsonArray(c.X + rx, c.Y - ry, c.Z - rz),
                    new JsonArray(c.X + rx, c.Y + ry, c.Z - rz), new JsonArray(c.X - rx, c.Y + ry, c.Z - rz),
                    new JsonArray(c.X - rx, c.Y - ry, c.Z + rz), new JsonArray(c.X + rx, c.Y - ry, c.Z + rz),
                    new JsonArray(c.X + rx, c.Y + ry, c.Z + rz), new JsonArray(c.X - rx, c.Y + ry, c.Z + rz));
                var faces = new JsonArray(
                    new JsonArray(0, 3, 2, 1), new JsonArray(4, 5, 6, 7),
                    new JsonArray(0, 1, 5, 4), new JsonArray(2, 3, 7, 6),
                    new JsonArray(1, 2, 6, 5), new JsonArray(3, 0, 4, 7));
                return StudioModule.CageOf(new JsonObject { ["points"] = pts, ["faces"] = faces })
                    ?? throw new CommandException($"{name}'s sphere cage failed.");
            }
            case "torus":
            {
                var c = Center();
                var R = Math.Max(0.01, Num("majorRadius", 1.0));
                var r = Math.Max(0.005, Num("minorRadius", 0.25));
                var segs = Math.Clamp((int)Math.Round(Num("segments", 12)), 4, 48);
                var sides = Math.Clamp((int)Math.Round(Num("sides", 4)), 4, 16);
                var pts = new JsonArray();
                var faces = new JsonArray();
                for (var i = 0; i < segs; i++)
                {
                    var u = 2 * Math.PI * i / segs;
                    var (cu, su) = (Math.Cos(u), Math.Sin(u));
                    for (var j = 0; j < sides; j++)
                    {
                        var v = 2 * Math.PI * j / sides;
                        var rad = R + r * Math.Cos(v);
                        pts.Add((JsonNode)new JsonArray(c.X + rad * cu, c.Y + rad * su, c.Z + r * Math.Sin(v)));
                    }
                }
                for (var i = 0; i < segs; i++)
                {
                    var ni = (i + 1) % segs;
                    for (var j = 0; j < sides; j++)
                    {
                        var nj = (j + 1) % sides;
                        faces.Add((JsonNode)new JsonArray(i * sides + j, ni * sides + j, ni * sides + nj, i * sides + nj));
                    }
                }
                return StudioModule.CageOf(new JsonObject { ["points"] = pts, ["faces"] = faces })
                    ?? throw new CommandException($"{name}'s torus cage failed.");
            }
            case "tube":
            {
                var raw = (b["pathPoints"] as JsonArray ?? []).OfType<JsonArray>().Where(p => p.Count == 3)
                    .Select(p => new Vec3(Parts.Eval(p[0], values, $"{name}'s pathPoints"), Parts.Eval(p[1], values, $"{name}'s pathPoints"), Parts.Eval(p[2], values, $"{name}'s pathPoints"))).ToList();
                if (raw.Count < 2) throw new CommandException($"{name}: a SubD tube needs at least two pathPoints.");
                var sides = Math.Clamp((int)Math.Round(Num("sides", 4)), 4, 16);
                var defR = Math.Max(0.005, Num("radius", 0.25));
                var radii = (b["radii"] as JsonArray)?.Select(x => Math.Max(0.005, Parts.Eval(x, values, $"{name}'s radii"))).ToList();
                var pts = new JsonArray();
                var faces = new JsonArray();
                Vec3 prevU = default;
                for (var i = 0; i < raw.Count; i++)
                {
                    var t = i == 0 ? raw[1] - raw[0] : i == raw.Count - 1 ? raw[^1] - raw[^2] : raw[i + 1] - raw[i - 1];
                    if (t.Length < 1e-9) t = Vec3.UnitZ; else t = t.Normalized();
                    Vec3 u;
                    if (i == 0)
                    {
                        var refV = Math.Abs(Vec3.Dot(t, Vec3.UnitZ)) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0);
                        u = Vec3.Cross(refV, t).Normalized();
                    }
                    else
                    {
                        u = prevU - t * Vec3.Dot(prevU, t);
                        if (u.Length < 1e-6) { var refV = Math.Abs(Vec3.Dot(t, Vec3.UnitZ)) < 0.9 ? Vec3.UnitZ : new Vec3(1, 0, 0); u = Vec3.Cross(refV, t); }
                        u = u.Normalized();
                    }
                    prevU = u;
                    var v = Vec3.Cross(t, u).Normalized();
                    var rad = radii != null && radii.Count > 0 ? radii[Math.Min(i, radii.Count - 1)] : defR;
                    for (var j = 0; j < sides; j++)
                    {
                        var a = 2 * Math.PI * j / sides;
                        var p = raw[i] + (u * Math.Cos(a) + v * Math.Sin(a)) * rad;
                        pts.Add((JsonNode)new JsonArray(p.X, p.Y, p.Z));
                    }
                }
                // Bottom cap (reversed so normal points along -t)
                var bot = new JsonArray();
                for (var j = sides - 1; j >= 0; j--) bot.Add((JsonNode)j);
                faces.Add((JsonNode)bot);
                // Side quads
                for (var i = 0; i < raw.Count - 1; i++)
                    for (var j = 0; j < sides; j++)
                    {
                        var nj = (j + 1) % sides;
                        faces.Add((JsonNode)new JsonArray(i * sides + j, i * sides + nj, (i + 1) * sides + nj, (i + 1) * sides + j));
                    }
                // Top cap
                var top = new JsonArray();
                var baseIdx = (raw.Count - 1) * sides;
                for (var j = 0; j < sides; j++) top.Add((JsonNode)(baseIdx + j));
                faces.Add((JsonNode)top);
                return StudioModule.CageOf(new JsonObject { ["points"] = pts, ["faces"] = faces })
                    ?? throw new CommandException($"{name}'s tube cage failed.");
            }
            default:
                throw new CommandException($"{name}: unknown SubD primitive „{prim}” (sphere, torus or tube).");
        }
    }

    internal static void Check(JsonObject b, string name)
    {
        if (b["stretch"] is { } s && (s is not JsonArray { Count: 3 } a || a.Any(x => x is not (null or JsonObject)))) throw new CommandException($"{name}'s stretch is [x, y, z], each null or {{by, from}}.");
        if ((string?)b["side"] is { } side && !StudioModule.SubDSides.Contains(side)) throw new CommandException($"The thickness lies {string.Join(", ", StudioModule.SubDSides)} of the surface.");
    }

    // ------------------------------------------------------------ written back

    /// <summary>
    /// A cage shaped for some values written back: each coordinate taken back by its stretch; one held by a formula keeps it, the point
    /// found by its number, or where it stands when the edit made or removed points.
    /// </summary>
    static void Write(JsonObject b, SubDCage next, IReadOnlyDictionary<string, double> values, string name)
    {
        var was = Cage(b, values, name);
        var cells = (b["cage"]!["points"] as JsonArray)!.OfType<JsonArray>().ToList();
        var held = Enumerable.Range(0, cells.Count).Where(i => cells[i].Any(c => FormulaOf(c) != null)).ToList();
        var same = next.Points.Length == was.Points.Length && next.Faces.Length == was.Faces.Length && next.Faces.Zip(was.Faces).All(x => x.First.SequenceEqual(x.Second));
        double[] k = [Scale(b, 0, values, name), Scale(b, 1, values, name), Scale(b, 2, values, name)];
        var points = new JsonArray();
        for (var i = 0; i < next.Points.Length; i++)
        {
            var p = next.Points[i];
            var from = same ? i : held.FirstOrDefault(h => (was.Points[h] - p).Length < 1e-9, -1);
            var c = new JsonArray();
            for (var axis = 0; axis < 3; axis++)
                c.Add((JsonNode?)(from >= 0 && FormulaOf(cells[from][axis]) is { } f ? JsonValue.Create(f) : JsonValue.Create(Math.Round(At(p, axis) / k[axis], 9))));
            points.Add((JsonNode)c);
        }
        var cage = StudioModule.CageJson(next);
        cage["points"] = points;
        b["cage"] = cage;
    }

    static JsonObject BodyOf(JsonObject def, string? name, string part)
    {
        var i = 0;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
            if (string.Equals(Parts.BodyName(b, ++i), name, StringComparison.OrdinalIgnoreCase))
                return Is(b) ? b : throw new CommandException($"„{name}” is not a free-form body.");
        throw new CommandException($"„{part}” has no body „{name}”.");
    }

    static IReadOnlyDictionary<string, double> ValuesOf(IModelView m, string? id, JsonObject def) =>
        m.Get(id ?? "") is { } e && Parts.IsInstance(e) ? Parts.Values(def, Parts.OwnOf(def, e)) : Parts.Values(def, null);

    /// <summary>The cage of a part's body on a placed part, for the SubD commands and the edit mode.</summary>
    internal static StudioModule.CageTarget Target(IModelView m, string? id, string name)
    {
        var e = m.Get(id ?? "") is { } x && Parts.IsInstance(x) ? x : throw new CommandException("Shape a part's cage on a placed part.");
        var (type, def) = PartSketches.PartOf(m, e.Id);
        var b = BodyOf(def, name, type.Name);
        var values = ValuesOf(m, e.Id, def);
        var cage = Cage(b, values, name);
        var (place, dir, _) = Parts.Placing(e, m);
        var off = Parts.Offset(b["offset"], values, name);
        var origin = place(off);
        var (dx, dy, dz) = (dir(new Vec3(1, 0, 0)), dir(new Vec3(0, 1, 0)), dir(Vec3.UnitZ));
        Vec3 Back(Vec3 d) => new(Vec3.Dot(d, dx), Vec3.Dot(d, dy), Vec3.Dot(d, dz));
        return new(cage, StudioModule.SymmetryOf(b), Options(b, values, name), b, p => place(off + p), w => Back(w - origin), dir, Back,
            (ctx, next, more) =>
            {
                if (SubD.Problem(next) is { } problem) throw new CommandException(problem);
                Write(b, next, values, name);
                more?.Invoke(b);
                // What this object shows is checked too: the part's defaults are checked as it is kept.
                Build(b, values, name);
                PartSketches.Commit(ctx, type, def);
            },
            () => { var r = Made(b, values, name); return new StudioModule.Built(r.Solid, r, r.Problem); },
            Part: true,
            More: o =>
            {
                o["body"] = name;
                o["cells"] = b["cage"]!["points"]!.DeepClone();
                o["local"] = new JsonArray([.. cage.Points.Select(p => (JsonNode)Features.J(p))]);
                o["stretch"] = b["stretch"]?.DeepClone();
                o["size"] = Extent(cage, Options(b, values, name)) is { } s ? Features.J(s) : null;
                if (FormulaOf(b["thickness"]) is { } t) o["thicknessFormula"] = t;
            });
    }

    /// <summary>How big the smooth shape is, not its cage (a surface's without its thickness).</summary>
    static Vec3? Extent(SubDCage cage, SubDOptions options) =>
        Subdivided(cage, options with { Thickness = 0 }).Solid is { } s && Measure.Bounds(s) is { } b ? b.Max - b.Min : null;

    /// <summary>A body's width, depth and height given: a number is its size now, a formula its size for good (the cage stretched with it).</summary>
    static void Size(JsonObject b, JsonObject a, IReadOnlyDictionary<string, double> values, string name)
    {
        if (!Axes.Any(a.ContainsKey)) return;
        var cage = Cage(b, values, name);
        var now = Extent(cage, Options(b, values, name)) ?? throw new CommandException($"{name} has no size to change.");
        var cells = (b["cage"]!["points"] as JsonArray)!.OfType<JsonArray>().ToList();
        var stretch = b["stretch"] as JsonArray ?? new JsonArray(null, null, null);
        for (var axis = 0; axis < 3; axis++)
        {
            if (!a.ContainsKey(Axes[axis])) continue;
            var formula = FormulaOf(a[Axes[axis]])?.Trim() is { Length: > 0 } f ? f : null;
            // Cleared: it stays as big as it is, following nothing.
            var to = a[Axes[axis]] == null ? At(now, axis) : Parts.Eval(a[Axes[axis]], values, $"{name}'s {Axes[axis]}");
            if (!(to > 1e-6)) { if (a[Axes[axis]] == null) continue; throw new CommandException($"{name}'s {Axes[axis]} is more than 0."); }
            if (At(now, axis) < 1e-6) throw new CommandException($"{name} is flat that way: it has no {Axes[axis]} to change.");
            for (var i = 0; i < cells.Count; i++)
                if (FormulaOf(cells[i][axis]) == null) cells[i][axis] = Math.Round(At(cage.Points[i], axis) * to / At(now, axis), 9);
            stretch[axis] = formula != null ? new JsonObject { ["by"] = formula, ["from"] = to } : null;
        }
        if (stretch.Any(x => x != null)) { if (stretch.Parent == null) b["stretch"] = stretch; } else b.Remove("stretch");
    }

    // ------------------------------------------------------------ commands

    /// <summary>What a new free-form body starts from: a shape of <c>studio.subdCreate</c>, or a solid of the model (a SubD solid's own cage).</summary>
    static JsonObject Start(ICommandContext ctx, JsonObject a, IReadOnlyDictionary<string, double> values)
    {
        var b = new JsonObject { ["op"] = Op };
        if (ctx.Model.Get((string?)a["sourceId"] ?? "") is { } source && source.Str("operation") == StudioModule.SubDOperation)
        {
            b["cage"] = source.Attrs["cage"]?.DeepClone();
            foreach (var key in new[] { "levels", "thickness", "side", "symmetry" }) if (source.Attrs[key] is { } v) b[key] = v.DeepClone();
            return b;
        }
        var ask = (JsonObject)a.DeepClone();
        // The shape with its sizes worked out: they are set on the smooth body after.
        double V(string key, double none) => a[key] == null ? none : Parts.Eval(a[key], values, $"The {key}");
        ask["width"] = V("width", 0.5);
        ask["length"] = V("depth", 0.5);
        ask["height"] = V("height", 0.5);
        if ((string?)a["shape"] == "cylinder") ask["radius"] = V("width", 0.5) / 2;
        // A box of two each way keeps the look of one; of one it would be an egg.
        else if ((string?)a["shape"] is null or "box" && a["segments"] == null) ask["segments"] = 2;
        if (a["sourceId"] != null) ask["shape"] = "fromSolid";
        b["cage"] = StudioModule.CageJson(StudioModule.NewCage(ctx, ask).Cage);
        return b;
    }

    static string FreeName(JsonObject def, string? given)
    {
        var taken = (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => Parts.BodyName(b, i + 1)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (given?.Trim() is { Length: > 0 } n) return taken.Contains(n) ? throw new CommandException($"The part has a body „{n}” already.") : n;
        var k = taken.Count + 1;
        while (taken.Contains($"Body {k}")) k++;
        return $"Body {k}";
    }

    /// <summary>
    /// {partId, shape: box | cylinder | plane, or sourceId: a solid of the model, name?, width?, depth?, height? (numbers or formulas),
    /// segments?, sides?, thickness?, side?, mode?, of?, offset?, material?} → {name}: a free-form body of the part.
    /// </summary>
    static JsonNode? Add(ICommandContext ctx, JsonObject a)
    {
        PartBodies.Use(ctx.Services);
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var values = Parts.Values(def, null);
        var b = Start(ctx, a, values);
        var name = FreeName(def, (string?)a["name"]);
        b["name"] = name;
        foreach (var key in new[] { "thickness", "side", "levels", "mode", "of", "offset", "material" }) if (a[key] is { } v) b[key] = v.DeepClone();
        if ((string?)a["shape"] == "plane" && b["thickness"] == null) b["thickness"] = 0.02;
        Size(b, a, values, name);
        (def["bodies"] as JsonArray ?? (JsonArray)(def["bodies"] = new JsonArray())).Add((JsonNode)b);
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["name"] = name };
    }

    /// <summary>{id: a placed part (or the part), body, width?, depth?, height?}: each a number (its size now), a formula (it follows it) or null (it follows nothing).</summary>
    static JsonNode? SetSize(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["id"]);
        var name = (string?)a["body"] ?? "";
        Size(BodyOf(def, name, type.Name), a, ValuesOf(ctx.Model, (string?)a["id"], def), name);
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    /// <summary>
    /// {id, body, vertices: [i…], x?, y?, z?}: where cage points stand in the body's frame, each a number, a formula of the part's
    /// parameters, or null (the formula let go, the point left where it is). A mirrored cage's other half follows.
    /// </summary>
    static JsonNode? SetPoints(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["id"]);
        var name = (string?)a["body"] ?? "";
        var b = BodyOf(def, name, type.Name);
        var values = ValuesOf(ctx.Model, (string?)a["id"], def);
        var cage = Cage(b, values, name);
        var cells = (b["cage"]!["points"] as JsonArray)!.OfType<JsonArray>().ToList();
        var picked = (a["vertices"] as JsonArray ?? []).Select(x => (int)(Json.Number(x) ?? -1)).ToList();
        if (picked.Count == 0 || picked.Any(i => i < 0 || i >= cells.Count)) throw new CommandException("Pick the cage's points.");
        var sym = StudioModule.SymmetryOf(b);
        var partners = sym is { } s ? SubD.Partners(cage, s.Point, s.Normal) : null;
        string[] keys = ["x", "y", "z"];
        for (var axis = 0; axis < 3; axis++)
        {
            if (!a.ContainsKey(keys[axis])) continue;
            var given = a[keys[axis]];
            var formula = FormulaOf(given)?.Trim() is { Length: > 0 } f ? f : null;
            var k = Scale(b, axis, values, name);
            double? to = given == null ? null : Parts.Eval(given, values, $"The points' {keys[axis]}");
            // Across the mirror: the other way; along it, the same.
            var across = sym is { } m && Math.Abs(At(m.Normal, axis)) > 0.5;
            void Put(int i, bool mirrored)
            {
                var v = to ?? At(cage.Points[i], axis);
                if (mirrored && to != null) v = -v;
                cells[i][axis] = formula != null ? mirrored ? $"-({formula})" : formula : Math.Round(v / k, 9);
            }
            foreach (var i in picked)
            {
                if (across && partners![i] == i && to is { } on && Math.Abs(on) > 1e-9) throw new CommandException("A point on the mirror plane stays on it.");
                Put(i, false);
            }
            foreach (var i in picked) if (partners != null && partners[i] >= 0 && partners[i] != i && !picked.Contains(partners[i])) Put(partners[i], across);
        }
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    /// <summary>{id: a SubD solid, name?} → {id}: a part of its shape, its width, depth and height the part's parameters; the solid stays.</summary>
    static JsonNode? FromSolid(ICommandContext ctx, JsonObject a)
    {
        var e = ctx.Model.Get((string?)a["id"] ?? "") is { } x && x.Str("operation") == StudioModule.SubDOperation ? x : throw new CommandException("Choose a SubD solid.");
        PartBodies.Use(ctx.Services);
        var b = Start(ctx, new JsonObject { ["sourceId"] = e.Id }, new Dictionary<string, double>());
        b["name"] = "Body 1";
        var none = new Dictionary<string, double>();
        if (!Cage(b, none, "Body 1").IsClosed && b["thickness"] == null) b["thickness"] = 0.02;
        var size = Extent(Cage(b, none, "Body 1"), Options(b, none, "Body 1")) ?? throw new CommandException($"„{e.Name}” has no body.");
        var ps = new JsonArray();
        var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var ask = new JsonObject();
        foreach (var (key, label, axis) in new[] { ("W", "Width", 0), ("D", "Depth", 1), ("H", "Height", 2) })
        {
            if (At(size, axis) < 1e-6) continue;
            values[key] = Math.Round(At(size, axis), 6);
            ps.Add((JsonNode)new JsonObject { ["key"] = key, ["label"] = label, ["kind"] = "length", ["default"] = values[key] });
            ask[Axes[axis]] = key;
        }
        Size(b, ask, values, "Body 1");
        var def = Parts.Check(new JsonObject { ["params"] = ps, ["bodies"] = new JsonArray(b) });
        var part = new Entity(ctx.NewId(), Parts.TypeClass, ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : e.Name, new JsonObject { ["def"] = def });
        ctx.Add(part);
        return new JsonObject { ["id"] = part.Id };
    }

    public static void Register(IModuleRegistry r)
    {
        r.Command("addPartSubD", "Free-form body", Add);
        r.Command("partSubDSize", "Size free-form body", SetSize);
        r.Command("partSubDPoints", "Place cage points", SetPoints);
        r.Command("partFromSubD", "Part from SubD solid", FromSolid);
    }
}
