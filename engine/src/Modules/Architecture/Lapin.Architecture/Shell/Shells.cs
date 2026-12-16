using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// The shell in the architecture module (docs/plan-shell-volume.md, decisions 3668–3669, 3676; stages 1 and 2): kept as a
/// <c>LapinShell</c> resource (<see cref="ShellModel"/>), read by queries, changed by commands of one undo step each, and built
/// through the space layout's build (<see cref="LayoutBuild"/>), so its walls, floors and rooms are what that build makes and keep
/// their GlobalIds when built again.
/// <para>Until the knives and rooms (stages 3–4) each storey's footprint builds as one room: the layout's text the shell writes
/// (<see cref="LayoutText(ShellRead)"/>) gives each storey one space of blocks covering its footprint, so the footprint's sides are
/// shell walls, the storey gets its floor and the room inside them.</para>
/// </summary>
public static class Shells
{
    /// <summary>The layout name a shell's elements are built under (their <c>spaceLayout.layout</c>): its id, so a renamed shell keeps them.</summary>
    public static string LayoutName(string shellId) => "shell:" + shellId;

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(ShellModel.Class, "Shell", [], "#b98a5c", Kind: "resource", Template: false));

        // The project's shells: [{id, name}].
        r.Query("shells", (q, _) => new JsonObject
        {
            ["shells"] = new JsonArray([.. q.Model.OfClass(ShellModel.Class).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .Select(e => (JsonNode)new JsonObject { ["id"] = e.Id, ["name"] = e.Name })]),
        });

        // A shell read ({id} its own spec, or {id?, spec} a draft not applied): its storeys' footprints (rings, segments with their
        // facing and axis, as below or own, edits, terraces and cantilevers), the source's parameters, what its last build made of
        // each storey and side, and whether that build is up to date. Never fails on a bad spec: it says so in problems.
        r.Query("readShell", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"] ?? (string?)a["name"], required: a["spec"] == null);
            var spec = a["spec"] is JsonObject s ? s : null;
            return ToJson(ShellModel.Read(q.Model, q.Services, shell, spec), q.Model);
        });

        // An edit made to a draft ({spec, id?, op}; ShellModel.Apply's ops): {spec, read}. Nothing in the model changes: edit mode
        // keeps its draft and applies it on leaving (architecture.applyShell).
        r.Query("shellOp", (q, a) =>
        {
            var shell = Find(q.Model, (string?)a["id"], required: false);
            var spec = a["spec"] as JsonObject ?? (shell != null ? ShellModel.SpecOf(shell) : throw new CommandException("Which shell?"));
            var op = a["op"] as JsonObject ?? throw new CommandException("Which edit? {op: push | outline | reset | values | source | rules, …}.");
            var next = ShellModel.Apply(spec, op, ShellModel.Read(q.Model, q.Services, shell, spec), q.Model);
            return new JsonObject { ["spec"] = next, ["read"] = ToJson(ShellModel.Read(q.Model, q.Services, shell, next), q.Model) };
        });

        // A new shell ({name?, spec? | footprint?: [[x, y], …] | rectangle?: [x1, y1, x2, y2]}): from a spec, a footprint drawn in plan
        // (a part with one extrusion to the top storey), a rectangle (W × D parameters), else the project's grid's extent, else
        // 12 × 9 m. {id, name}.
        r.Command("createShell", "New shell", (ctx, a) =>
        {
            JsonObject spec;
            var top = ShellModel.TopOf(ctx.Model, 0);
            if (a["spec"] is JsonObject given) spec = ShellModel.Check(given, ctx.Model);
            else if (FootprintLoops(a["footprint"]) is { Count: > 0 } loops)
                spec = ShellModel.Check(new JsonObject { ["source"] = new JsonObject { ["def"] = ShellModel.DefFromOutline(loops, top) } }, ctx.Model);
            else
            {
                var (x1, y1, x2, y2) = a["rectangle"] is JsonArray { Count: 4 } rc
                    ? (Json.Number(rc[0]) ?? 0, Json.Number(rc[1]) ?? 0, Json.Number(rc[2]) ?? 12, Json.Number(rc[3]) ?? 9)
                    : GridExtent(ctx.Model) ?? (0, 0, 12, 9);
                if (!(x2 - x1 > 0.5) || !(y2 - y1 > 0.5)) throw new CommandException("A shell's rectangle is half a metre a side at least.");
                spec = ShellModel.Check(new JsonObject
                {
                    ["source"] = new JsonObject { ["def"] = ShellModel.DefRectangle(x2 - x1, y2 - y1, top), ["at"] = new JsonArray(x1, y1) },
                }, ctx.Model);
            }
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NextName(ctx.Model);
            if (ctx.Model.OfClass(ShellModel.Class).Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"There is a shell called „{name}” already.");
            var e = new Entity(ctx.NewId(), ShellModel.Class, name, spec);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id, ["name"] = name };
        });

        // One edit made to a shell, one undo step ({id, op}: ShellModel.Apply's ops); what scripts and the notebook use. {spec}.
        r.Command("editShell", "Edit shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            var op = a["op"] as JsonObject ?? throw new CommandException("Which edit?");
            var spec = ShellModel.SpecOf(shell);
            var next = ShellModel.Apply(spec, op, ShellModel.Read(ctx.Model, ctx.Services, shell, spec), ctx.Model);
            Write(ctx, shell, next, null);
            return new JsonObject { ["spec"] = next.DeepClone() };
        });

        // Edit mode left (decision 3676): the draft written and built, one undo step ({id, spec?, name?, build?: true}). Built through
        // the space layout's build with the same GlobalIds; nothing is rebuilt when what it builds from (the footprints, the storeys'
        // levels and heights, the rules) has not changed since the last build. {changed, built, counts, keptIds, warnings}.
        r.Command("applyShell", "Apply shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            var spec = a["spec"] is JsonObject s ? ShellModel.Check(s, ctx.Model) : ShellModel.SpecOf(shell);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n && n != shell.Name ? n : null;
            if (name != null && ctx.Model.OfClass(ShellModel.Class).Any(x => x.Id != shell.Id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"There is a shell called „{name}” already.");
            var changed = !JsonNode.DeepEquals(spec, ShellModel.SpecOf(shell)) || name != null;
            if (changed) shell = Write(ctx, shell, spec, name);
            var o = new JsonObject { ["changed"] = changed, ["built"] = false };
            if (a["build"] is JsonValue bv && bv.TryGetValue<bool>(out var b) && !b) return o;
            var built = Build(ctx, shell, force: false);
            foreach (var (k, v) in built) if (k != "changed") o[k] = v?.DeepClone();
            return o;
        });

        // The shell built again whether or not it changed ({id}): what Build in edit mode does.
        r.Command("buildShell", "Build shell", (ctx, a) => Build(ctx, Find(ctx.Model, (string?)a["id"], required: true)!, force: true));

        // {id}: a shell taken away; what it built stays (as a space layout's does). Undo brings it back.
        r.Command("deleteShell", "Delete shell", (ctx, a) =>
        {
            var shell = Find(ctx.Model, (string?)a["id"], required: true)!;
            ctx.Remove(shell.Id);
            return null;
        });
    }

    /// <summary>A footprint given as one ring ([[x, y], …]) or several ([[[x, y], …], …]).</summary>
    static List<IReadOnlyList<Vec2>> FootprintLoops(JsonNode? n) =>
        n is JsonArray arr && arr.FirstOrDefault() is JsonArray first
            ? first.FirstOrDefault() is JsonArray ? ShellModel.Loops(arr) : ShellModel.Loops(new JsonArray(arr.DeepClone()))
            : [];

    static Entity? Find(IModelView m, string? idOrName, bool required)
    {
        if (idOrName is { Length: > 0 })
        {
            if (m.Get(idOrName) is { Class: ShellModel.Class } e) return e;
            if (m.OfClass(ShellModel.Class).FirstOrDefault(x => string.Equals(x.Name, idOrName, StringComparison.OrdinalIgnoreCase)) is { } named) return named;
            throw new CommandException("There is no such shell.");
        }
        return required ? throw new CommandException("Which shell?") : null;
    }

    static string NextName(IModelView m)
    {
        var taken = m.OfClass(ShellModel.Class).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++) if (!taken.Contains($"Shell {i}")) return $"Shell {i}";
    }

    /// <summary>The extent of the project's grid's axes (first and last along x and along y), when it has both.</summary>
    static (double, double, double, double)? GridExtent(IModelView m)
    {
        var (xs, ys) = ShellModel.Axes(m);
        return xs.Count >= 2 && ys.Count >= 2 && xs[^1].At - xs[0].At > 0.5 && ys[^1].At - ys[0].At > 0.5 ? (xs[0].At, ys[0].At, xs[^1].At, ys[^1].At) : null;
    }

    static Entity Write(ICommandContext ctx, Entity shell, JsonObject spec, string? name)
    {
        var attrs = shell.CloneAttrs();
        foreach (var k in new[] { "source", "storeys", "rules" }) attrs.Remove(k);
        foreach (var (k, v) in spec) attrs[k] = v?.DeepClone();
        var next = shell.With(name: name, attrs: attrs);
        ctx.Replace(next);
        return ctx.Model.Get(shell.Id)!;
    }

    // ─── Build ───────────────────────────────────────────────────────────

    /// <summary>A storey's label in the layout's text: L1, L2… from the lowest storey the shell reaches.</summary>
    static string Label(int i) => "L" + (i + 1).ToString(CultureInfo.InvariantCulture);
    static string SpaceId(int i) => "body" + (i + 1).ToString(CultureInfo.InvariantCulture);

    static string Pos(double v) => v < 0 ? "0-" + SpaceLayout.LayoutText.Num(-v) : SpaceLayout.LayoutText.Num(v);

    /// <summary>
    /// The space layout's text a shell builds from (until knives and rooms, stages 3–4): each storey one space ("body1" named after
    /// the storey) given the rectangles that cover its footprint; the module 1 cm when a corner is off the 10 cm one. The
    /// storeys mapped to the project's by id (<c>rules.storeys</c>). Throws when a footprint is not orthogonal.
    /// </summary>
    public static (string Text, JsonObject Storeys) LayoutText(ShellRead read)
    {
        if (read.Storeys.Count == 0) throw new CommandException(read.Problems.FirstOrDefault() ?? "The shell has no footprint on any storey.");
        if (read.Storeys.FirstOrDefault(s => !s.Orthogonal) is { } bad)
            throw new CommandException(bad.Problems.FirstOrDefault(p => p.Contains("orthogonal", StringComparison.Ordinal)) ?? $"The footprint on {bad.Storey.Name} is not orthogonal: this stage builds orthogonal shells only.");
        var sb = new StringBuilder();
        sb.Append("title: ").Append(read.Name).Append('\n');
        var all = read.Storeys.SelectMany(s => s.Rings).SelectMany(r => r.Points).SelectMany(p => new[] { p.X, p.Y });
        if (all.Any(v => Math.Abs(v * 10 - Math.Round(v * 10)) > 1e-6)) sb.Append("module: 0.01\n");
        for (var i = 0; i < read.Storeys.Count; i++)
            sb.Append(SpaceId(i)).Append(" = room \"").Append(read.Storeys[i].Storey.Name.Replace("\"", "'")).Append("\"\n");
        var storeys = new JsonObject();
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            storeys[Label(i)] = read.Storeys[i].Storey.Id;
            foreach (var (x1, x2, y1, y2) in ShellFootprints.Rectangles(read.Storeys[i].Rings))
                sb.Append(Label(i)).Append(" + ").Append(SpaceId(i)).Append(": ").Append(Pos(x1)).Append("..").Append(Pos(x2)).Append(", ").Append(Pos(y1)).Append("..").Append(Pos(y2)).Append('\n');
        }
        return (sb.ToString(), storeys);
    }

    /// <summary>The rules the build gets: the shell's own, its storeys mapped, no stair and no doors or windows by default yet.</summary>
    static JsonObject Rules(ShellRead read, JsonObject storeys)
    {
        var rules = read.Spec["rules"]?.DeepClone() as JsonObject ?? new JsonObject();
        rules["storeys"] = storeys.DeepClone();
        if (!rules.ContainsKey("openingDefaults")) rules["openingDefaults"] = false;
        if (!rules.ContainsKey("stair")) rules["stair"] = false;
        return rules;
    }

    /// <summary>What a build depends on, hashed: the text, the rules, and the storeys' levels and heights (the walls' heights).</summary>
    static string Hash(string text, JsonObject rules, IModelView m, ShellRead read)
    {
        var sb = new StringBuilder(text).Append('\n').Append(rules.ToJsonString());
        foreach (var s in read.Storeys) sb.Append('\n').Append(s.Storey.Id).Append(' ').Append(s.Storey.Num("elevation").ToString("R", CultureInfo.InvariantCulture)).Append(' ').Append(s.Storey.Num("height", 3).ToString("R", CultureInfo.InvariantCulture));
        return Convert.ToHexString(Md5.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>What the shell's last build made that is still in the model.</summary>
    static List<Entity> BuiltBy(IModelView m, string shellId)
    {
        var layout = LayoutName(shellId);
        return [.. m.Entities.Where(e => e.Attrs[LayoutBuild.Key] is JsonObject o && (string?)o["layout"] == layout)];
    }

    /// <summary>Whether the shell's last build is what it would build now (and its elements are there).</summary>
    public static bool UpToDate(IModelView m, ShellRead read, Entity shell)
    {
        if ((string?)shell.Attrs["built"]?["hash"] is not { } hash || BuiltBy(m, shell.Id).Count == 0) return false;
        try
        {
            var (text, storeys) = LayoutText(read);
            return Hash(text, Rules(read, storeys), m, read) == hash;
        }
        catch (CommandException) { return false; }
    }

    static JsonObject Build(ICommandContext ctx, Entity shell, bool force)
    {
        var read = ShellModel.Read(ctx.Model, ctx.Services, shell);
        var (text, storeys) = LayoutText(read);
        var rules = Rules(read, storeys);
        var hash = Hash(text, rules, ctx.Model, read);
        if (!force && (string?)shell.Attrs["built"]?["hash"] == hash && BuiltBy(ctx.Model, shell.Id).Count > 0)
            return new JsonObject { ["built"] = false, ["upToDate"] = true };
        var r = LayoutBuild.Build(ctx, new JsonObject { ["text"] = text, ["name"] = LayoutName(shell.Id), ["rules"] = rules });
        var now = ctx.Model.Get(shell.Id)!;
        var attrs = now.CloneAttrs();
        attrs["built"] = new JsonObject { ["hash"] = hash, ["layout"] = LayoutName(shell.Id) };
        ctx.Replace(now.With(attrs: attrs));
        return new JsonObject
        {
            ["built"] = true, ["upToDate"] = true, ["counts"] = r["counts"]?.DeepClone(), ["keptIds"] = r["keptIds"]?.DeepClone(),
            ["replaced"] = r["replaced"]?.DeepClone(), ["warnings"] = r["warnings"]?.DeepClone(), ["text"] = text,
        };
    }

    // ─── What a read answers ─────────────────────────────────────────────

    static JsonArray P(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));
    static JsonArray Ring(FootRing r) => new([.. r.Points.Select(p => (JsonNode)P(p))]);
    static JsonArray Rings(IEnumerable<FootRing> rs) => new([.. rs.Select(r => (JsonNode)new JsonObject { ["points"] = Ring(r), ["hole"] = r.Hole, ["area"] = Math.Round(r.Area, 4) })]);

    static string? AxisOn(Vec2 a, Vec2 b, ShellRead read)
    {
        if (Math.Abs(a.X - b.X) < 1e-6) return read.AxesX.FirstOrDefault(x => Math.Abs(x.At - a.X) < 1e-4).Name;
        if (Math.Abs(a.Y - b.Y) < 1e-6) return read.AxesY.FirstOrDefault(y => Math.Abs(y.At - a.Y) < 1e-4).Name;
        return null;
    }

    /// <summary>
    /// What <c>architecture.readShell</c> answers. Ids (decision 3676): a storey's footprint <c>shellId/storeyId</c>, a side
    /// <c>l{ring}s{side}</c> on its storey (rings from the lowest, sides from each ring's lowest corner, counter-clockwise round an
    /// outline); <c>built</c> maps them to the elements the last build made (the storey's room and floor, each side's walls).
    /// </summary>
    public static JsonObject ToJson(ShellRead read, IModelView m)
    {
        var shell = read.Id != null ? m.Get(read.Id) : null;
        var made = read.Id != null ? BuiltBy(m, read.Id) : [];
        var storeys = new JsonArray();
        foreach (var s in read.Storeys)
        {
            var segments = new JsonArray();
            for (var ri = 0; ri < s.Rings.Count; ri++)
            {
                var r = s.Rings[ri];
                for (var k = 0; k < r.Points.Count; k++)
                {
                    var (a, b) = (r.Points[k], r.Points[(k + 1) % r.Points.Count]);
                    segments.Add((JsonNode)new JsonObject
                    {
                        ["id"] = ShellModel.SegmentId(ri, k), ["a"] = P(a), ["b"] = P(b), ["length"] = Math.Round((b - a).Length, 4),
                        ["facing"] = ShellFootprints.Facing(ShellFootprints.Outward(a, b)), ["hole"] = r.Hole, ["axis"] = AxisOn(a, b, read),
                    });
                }
            }
            var so = new JsonObject
            {
                ["id"] = read.Id != null ? $"{read.Id}/{s.Storey.Id}" : s.Storey.Id,
                ["storeyId"] = s.Storey.Id, ["name"] = s.Storey.Name,
                ["elevation"] = s.Storey.Num("elevation"), ["height"] = s.Storey.Num("height", 3), ["cut"] = Math.Round(s.Cut, 6),
                ["own"] = s.Own, ["from"] = s.From, ["edits"] = s.Edits.DeepClone(),
                ["orthogonal"] = s.Orthogonal,
                ["base"] = Rings(s.Base), ["rings"] = Rings(s.Rings), ["area"] = Math.Round(ShellFootprints.Area(s.Rings), 4),
                ["segments"] = segments,
                ["terraces"] = Rings(s.Terraces.Where(t => !t.Hole)), ["cantilevers"] = Rings(s.Cantilevers.Where(t => !t.Hole)),
                ["problems"] = new JsonArray([.. s.Problems.Select(p => (JsonNode)p)]),
            };
            if (made.Count > 0) so["built"] = BuiltOn(m, s, made);
            storeys.Add((JsonNode)so);
        }
        return new JsonObject
        {
            ["id"] = read.Id, ["name"] = read.Name, ["ok"] = read.Problems.Count == 0 && read.Storeys.Count > 0,
            ["problems"] = new JsonArray([.. read.Problems.Select(p => (JsonNode)p)]),
            ["spec"] = read.Spec.DeepClone(),
            ["params"] = read.Params.DeepClone(),
            ["axes"] = new JsonObject
            {
                ["x"] = new JsonArray([.. read.AxesX.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["at"] = x.At })]),
                ["y"] = new JsonArray([.. read.AxesY.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["at"] = x.At })]),
            },
            ["storeys"] = storeys,
            ["layout"] = read.Id != null ? LayoutName(read.Id) : null,
            ["builtCount"] = made.Count,
            ["upToDate"] = shell != null && read.Problems.Count == 0 && UpToDate(m, read, shell),
        };
    }

    /// <summary>What the last build made on a storey: its room, its floor, each side's walls (the walls on the side's line that overlap it).</summary>
    static JsonObject BuiltOn(IModelView m, ShellStorey s, List<Entity> made)
    {
        var here = made.Where(e => Spatial.StoreyOf(m, e.Id)?.Id == s.Storey.Id).ToList();
        var walls = here.Where(e => e.Class == IfcClass.Wall).ToList();
        var sides = new JsonObject();
        for (var ri = 0; ri < s.Rings.Count; ri++)
        {
            var r = s.Rings[ri];
            for (var k = 0; k < r.Points.Count; k++)
            {
                var (a, b) = (r.Points[k], r.Points[(k + 1) % r.Points.Count]);
                var d = (b - a).Normalized();
                var len = (b - a).Length;
                var on = walls.Where(w =>
                {
                    var (p, q) = (Walls.Start(w), Walls.End(w));
                    if (Math.Abs(Vec2.Cross(d, p - a)) > 1e-3 || Math.Abs(Vec2.Cross(d, q - a)) > 1e-3) return false;
                    var (t0, t1) = (Vec2.Dot(p - a, d), Vec2.Dot(q - a, d));
                    return Math.Min(Math.Max(t0, t1), len) - Math.Max(Math.Min(t0, t1), 0) > 1e-3;
                }).Select(w => (JsonNode)w.Id).ToArray();
                if (on.Length > 0) sides[ShellModel.SegmentId(ri, k)] = new JsonArray(on);
            }
        }
        return new JsonObject
        {
            ["rooms"] = new JsonArray([.. here.Where(e => e.Class == IfcClass.Space).Select(e => (JsonNode)e.Id)]),
            ["floors"] = new JsonArray([.. here.Where(e => e.Class == IfcClass.Slab).Select(e => (JsonNode)e.Id)]),
            ["walls"] = sides,
        };
    }
}
