using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture.Shell;
using Lapin.Architecture.SpaceLayout;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// Build shell: a board's cells sent to the one Shell (docs/plan-shell-simple.md, rooms first, decisions 3840–3851), never a
/// second, weaker one. The board writes what the Shell's own edit mode would write, and builds it through
/// <c>architecture.applyShell</c> (<c>conflict: "auto"</c>, under the shell's guard, decisions 3841–3842), all in the command's one
/// undo step:
/// <list type="bullet">
/// <item>the <b>body</b>: the cells' union, extruded from the board's storey for that storey's height (a footprint drawn, as
/// <c>createShell {footprint}</c> makes one);</item>
/// <item>the <b>lines</b>: a knife along every partition (exact, to the millimetre, on the board's storey only), each across the
/// whole footprint; the cells it makes that lie in one board cell are given to the same room, so no wall stands between them
/// (two areas named the same make one room);</item>
/// <item>the <b>rooms</b>: one programme entry per cell (its key, name, function; <c>roomConfig</c>'s target, minWidth, maxRatio,
/// kind, style; an outdoor function makes an outdoor space, a stair a stair);</item>
/// <item>the <b>needs</b>: a connector of kind adjacency between two cells is <c>a ~ b</c>, of kind flow <c>a door b</c>;
/// <c>roomConfig.facade</c> is <c>a facade S</c>.</item>
/// </list>
/// An arc side on the outline (decisions 4390–4399) goes into the body in its chords by the one rule (the Shell's body is a part
/// sketched with straight sides), so its walls are short straight pieces along the arc; a side two cells share that is an arc is
/// refused with a message, the Shell's lines being straight.
/// The shell made is remembered on the board (<c>shellId</c>): built again, the same shell is rewritten (its style, rules, attic,
/// edges and the needs the user added kept), so its walls and rooms keep their GlobalIds. What the cells' <c>roomConfig</c> holds
/// beyond that (finishes, doors and windows by side) is not carried: the Shell's rules place the doors and windows.
/// </summary>
public static class IdeationShell
{
    /// <summary>The spec keys a shell keeps when a board writes it again: what the board does not draw.</summary>
    static readonly string[] Kept = ["rules", "style", "attic", "edges", "axes", "inputs"];

    public static JsonObject Build(ICommandContext ctx, Entity board)
    {
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("The Shell is the architecture module's: not here.");
        var create = catalog.Command("architecture.createShell") ?? throw new CommandException("The Shell is the architecture module's, not in this product.");
        var apply = catalog.Command("architecture.applyShell") ?? throw new CommandException("The Shell is the architecture module's, not in this product.");

        var complex = CellComplex.Of(ctx.Model, board.Id);
        if (complex.Cells.Count == 0) throw new CommandException("The board has no cells: draw the rooms first.");
        if (complex.Overlaps.Count > 0)
        {
            var (oa, ob, area) = complex.Overlaps[0];
            throw new CommandException($"„{complex.Cells[oa].Entity.Name}” and „{complex.Cells[ob].Entity.Name}” overlap ({area:0.##} m²): draw them side by side, touching.");
        }
        // A side two cells share that is an arc (decision 4396): the Shell's lines are straight across its body, so it is said, not
        // cut into a fan of lines. An arc on the outline goes, in its chords by the one rule, into the body.
        if (complex.Partitions.FirstOrDefault(p => p.Curved) is { } bentSide)
        {
            var (ca, cb) = (complex.Cells[bentSide.Owners[0]].Entity.Name, complex.Cells[bentSide.Owners[1]].Entity.Name);
            throw new CommandException($"„{ca}” and „{cb}” share an arc side: the Shell's lines between rooms are straight. Make that side straight (right click → Make it straight), or keep arcs on the outline.");
        }
        var storey = BoardStorey(ctx.Model, board);
        var elevation = storey.Num("elevation");
        var height = storey.Num("height", 3);

        // The body: the cells' union, one outline.
        var segs = new List<RegionBooleans.Seg>();
        for (var c = 0; c < complex.Cells.Count; c++)
        {
            var pts = complex.Cells[c].Points;
            for (var i = 0; i < pts.Count; i++) segs.Add(new(pts[i], pts[(i + 1) % pts.Count], 0, c));
        }
        var rings = ShellFootprints.FromRegions(RegionBooleans.Apply(segs, complex.Cells.Count, RegionBooleans.Op.Union, 1e-7));
        var outers = rings.Where(r => !r.Hole).ToList();
        if (outers.Count != 1)
            throw new CommandException($"The cells make {outers.Count} separate outlines: a shell is one building, so its cells touch (within a millimetre).");
        var warnings = new JsonArray();
        if (rings.Any(r => r.Hole)) warnings.Add((JsonNode)"The cells leave a courtyard: the shell's body fills it, unassigned (draw it as an outdoor cell).");

        // The rooms: a programme entry per cell, by its key.
        var shellId = board.Str("shellId") is { } sid && ctx.Model.Get(sid) is { Class: ShellModel.Class } ? sid : null;
        var shell = shellId != null ? ctx.Model.Get(shellId) : null;
        var old = shell != null ? ShellModel.SpecOf(shell) : new JsonObject();
        var oldEntries = (old["programme"] as JsonArray ?? []).OfType<JsonObject>().Where(p => (string?)p["id"] is not null).ToDictionary(p => (string)p["id"]!);
        var programme = new JsonArray();
        var keys = new Dictionary<string, string>();
        foreach (var cell in complex.Cells)
        {
            var key = cell.Entity.Str("key") is { } k && Regex.IsMatch(k, @"^[\p{L}_][\p{L}\p{N}_-]*$") ? k : "c" + Regex.Replace(cell.Entity.Id, @"[^\p{L}\p{N}_-]", "");
            keys[cell.Entity.Id] = key;
            programme.Add((JsonNode)Entry(cell.Entity, key, oldEntries.GetValueOrDefault(key)));
        }

        // The lines: a knife along each partition, on this storey.
        var knives = Knives(complex, storey.Id);

        var spec = new JsonObject
        {
            ["source"] = new JsonObject
            {
                ["def"] = ShellModel.DefFromOutline([outers[0].Points], height),
                ["values"] = new JsonObject { [ShellModel.TopParam] = Math.Round(height, 6) },
                ["z"] = Math.Round(elevation, 6),
            },
            ["storeys"] = new JsonObject(),
            ["programme"] = programme,
        };
        if (knives.Count > 0) spec["knives"] = knives;
        foreach (var k in Kept) if (old[k] is { } v) spec[k] = v.DeepClone();

        // The needs: the board's, and those the user added to the shell since (the board's last ones taken out first).
        var derived = Needs(ctx.Model, board, complex, keys);
        var before = (board.Attrs["shellNeeds"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var needs = (old["needs"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>().Where(n => !before.Contains(n)).Concat(derived).Distinct().ToList();
        if (needs.Count > 0) spec["needs"] = new JsonArray([.. needs.Select(n => (JsonNode)n)]);

        // The cells the knives make, each given to the board cell it lies in.
        var read = ShellModel.Read(ctx.Model, ctx.Services, shell, ShellModel.Check(spec, ctx.Model));
        var st = read.Storeys.FirstOrDefault(s => s.Storey.Id == storey.Id)
            ?? throw new CommandException($"The shell's body does not reach „{storey.Name}”: {string.Join(" ", read.Problems)}");
        var assign = new JsonObject();
        var unassigned = 0;
        foreach (var sc in st.Cells)
        {
            var owner = complex.Cells.FirstOrDefault(c => Polygon2.Inside([c.Points.ToArray()], sc.Seed));
            if (owner == null) { unassigned++; continue; }
            assign[sc.Id] = keys[owner.Entity.Id];
        }
        if (unassigned > 0) warnings.Add((JsonNode)$"{unassigned} piece(s) of the body lie in no cell: they stay unassigned.");
        spec["assign"] = new JsonObject { [storey.Id] = assign };

        var made = false;
        if (shellId == null)
        {
            var name = FreeName(ctx.Model, board.Name);
            shellId = (string?)create.Handler(ctx, new JsonObject { ["name"] = name, ["spec"] = spec.DeepClone() })?["id"]
                ?? throw new CommandException("The shell was not made.");
            made = true;
        }
        var built = apply.Handler(ctx, new JsonObject { ["id"] = shellId, ["spec"] = spec.DeepClone(), ["conflict"] = "auto" }) as JsonObject ?? new JsonObject();

        var b = ctx.Model.Get(board.Id)!;
        var attrs = b.CloneAttrs();
        attrs["shellId"] = shellId;
        attrs["shellNeeds"] = new JsonArray([.. derived.Select(n => (JsonNode)n)]);
        IdeationLog.Add(ctx, b, attrs, "buildShell", null, null, $"Built the shell from {complex.Cells.Count} cell(s)");
        ctx.Replace(b.With(attrs: attrs));

        var o = new JsonObject { ["shellId"] = shellId, ["made"] = made, ["rooms"] = programme.Count, ["knives"] = knives.Count, ["warnings"] = warnings };
        foreach (var k in new[] { "built", "changed", "counts", "warnings" })
            if (built[k] is { } v)
            {
                if (k == "warnings" && v is JsonArray more) { foreach (var w in more) warnings.Add(w?.DeepClone()); continue; }
                o[k] = v.DeepClone();
            }
        return o;
    }

    /// <summary>The board's storey, else the project's lowest.</summary>
    public static Entity BoardStorey(IModelView m, Entity board) =>
        board.Str("storeyId") is { } id && m.Get(id) is { Class: IfcClass.BuildingStorey } s ? s
            : Spatial.Storeys(m).FirstOrDefault() ?? throw new CommandException("The project has no storey to build on.");

    static string FreeName(IModelView m, string name)
    {
        var taken = m.OfClass(ShellModel.Class).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name)) return name;
        for (var i = 2; ; i++) if (!taken.Contains($"{name} {i}")) return $"{name} {i}";
    }

    /// <summary>A cell as the Shell's programme entry: what the Shell knows of a room, over what the user set on it in the Shell.</summary>
    static JsonObject Entry(Entity cell, string key, JsonObject? old)
    {
        var o = old?.DeepClone() as JsonObject ?? new JsonObject();
        o["id"] = key;
        var rc = cell.Attrs["roomConfig"] as JsonObject ?? new JsonObject();
        var function = Regex.Replace(((string?)rc["function"] ?? cell.Str("function") ?? "Room").Trim(), @"\s+", "");
        if (function.Length == 0) function = "Room";
        var kind = ((string?)rc["kind"])?.ToLowerInvariant() is { } given && SpaceKinds.All.Contains(given) ? given
            : SpaceKinds.OutdoorKinds.Contains(function.ToLowerInvariant()) ? SpaceKinds.Outdoor
            : function.ToLowerInvariant() is "stair" or "stairs" or "staircase" ? SpaceKinds.Stair
            : SpaceKinds.Room;
        if (kind == SpaceKinds.Outdoor && !SpaceKinds.OutdoorKinds.Contains(function.ToLowerInvariant())) function = "terrace";
        o["kind"] = kind;
        o["function"] = kind == SpaceKinds.Outdoor ? function.ToLowerInvariant() : function;
        o["name"] = cell.Name.Replace("\"", "'");
        foreach (var (from, to) in new[] { ("target", "target"), ("minWidth", "width"), ("maxRatio", "ratio") })
            if (Json.Number(rc[from]) is { } v && v > 0) o[to] = Math.Round(v, 4);
        if (cell.Str("status") == "locked") o["locked"] = true;
        if (((string?)rc["style"])?.Trim() is { Length: > 0 } style) o["style"] = style;
        return o;
    }

    /// <summary>A knife along each partition: x and y lines by their position, leaning ones through their two ends, on one storey.</summary>
    static JsonArray Knives(CellComplex complex, string storeyId)
    {
        var xs = new List<double>();
        var ys = new List<double>();
        var ds = new List<(Vec2 A, Vec2 B)>();
        foreach (var p in complex.Partitions)
        {
            var d = p.B - p.A;
            if (Math.Abs(d.X) <= CellComplex.Tol) Add(xs, (p.A.X + p.B.X) / 2);
            else if (Math.Abs(d.Y) <= CellComplex.Tol) Add(ys, (p.A.Y + p.B.Y) / 2);
            else if (!ds.Any(x => OnLine(x.A, x.B, p.A) && OnLine(x.A, x.B, p.B))) ds.Add((p.A, p.B));
        }
        var o = new JsonArray();
        var storeys = () => new JsonArray(storeyId);
        var i = 0;
        foreach (var x in xs.Order()) o.Add((JsonNode)new JsonObject { ["id"] = $"ix{++i}", ["dir"] = "x", ["at"] = Math.Round(x, 3), ["exact"] = true, ["storeys"] = storeys() });
        i = 0;
        foreach (var y in ys.Order()) o.Add((JsonNode)new JsonObject { ["id"] = $"iy{++i}", ["dir"] = "y", ["at"] = Math.Round(y, 3), ["exact"] = true, ["storeys"] = storeys() });
        i = 0;
        foreach (var (a, b) in ds) o.Add((JsonNode)new JsonObject { ["id"] = $"id{++i}", ["dir"] = "d", ["a"] = Ideations.Pt(a), ["b"] = Ideations.Pt(b), ["exact"] = true, ["storeys"] = storeys() });
        return o;

        static void Add(List<double> list, double v) { if (!list.Any(x => Math.Abs(x - v) <= CellComplex.Tol)) list.Add(v); }
    }

    static bool OnLine(Vec2 a, Vec2 b, Vec2 p)
    {
        var d = b - a;
        var len = d.Length;
        return len > 0 && Math.Abs((p.X - a.X) * d.Y - (p.Y - a.Y) * d.X) / len <= CellComplex.Tol;
    }

    /// <summary>The needs the board's connectors and cells say, in the space layout's words.</summary>
    static List<string> Needs(IModelView m, Entity board, CellComplex complex, Dictionary<string, string> keys)
    {
        var o = new List<string>();
        foreach (var l in Ideations.Items(m, board.Id, Ideations.LinkClass))
        {
            if (!keys.TryGetValue(l.Str("fromId") ?? "", out var a) || !keys.TryGetValue(l.Str("toId") ?? "", out var b) || a == b) continue;
            var need = (l.Str("kind") ?? "flow") switch { "adjacency" => $"{a} ~ {b}", "flow" => $"{a} door {b}", _ => null };
            if (need != null && !o.Contains(need)) o.Add(need);
        }
        foreach (var c in complex.Cells)
            if (((string?)(c.Entity.Attrs["roomConfig"] as JsonObject)?["facade"])?.Trim().ToUpperInvariant() is { Length: > 0 } f && Regex.IsMatch(f, @"^[NESW]{1,2}$"))
                o.Add($"{keys[c.Entity.Id]} facade {f}");
        return o;
    }
}
