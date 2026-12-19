using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// The bridge from a shell to the space layout's text (docs/plan-shell-volume.md §2.3, §2.5, decision 3670, 3672; stage 3,
/// <c>layout_from_shell</c>): the grid's axes, a programme, and per storey a cut tree made from its cells (blocks where the cells
/// are no guillotine cut), its positions written as the knives' references (<c>B</c>, <c>B+1.2</c>, <c>B+hall_w</c>), so the
/// space layout's engine (roles, Adjust, the checks, the build) runs on the shell unchanged. The knife needs no language of its own.
/// </summary>
public static class ShellLayout
{
    /// <summary>A storey's label in the text: L1, L2… from the lowest storey the shell reaches.</summary>
    public static string Label(int i) => "L" + (i + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The space an unassigned cell builds as: its own room (so the footprint stays whole), named by the cell. A storey of one
    /// cell, none assigned, is the storey's one room (<c>body1</c>), as stages 1–2 built it.
    /// </summary>
    public static string UnassignedId(int storey, string cell, bool only) =>
        only ? "body" + (storey + 1).ToString(CultureInfo.InvariantCulture) : $"u{storey + 1}_" + Regex.Replace(cell, @"[^A-Za-z0-9]", "_");

    /// <summary>What the text gives the build and Adjust beside itself.</summary>
    public sealed record Result(string Text, JsonObject Storeys, JsonObject Inputs, List<(string Storey, char Dir, double At)> Fixed,
        Dictionary<string, Dictionary<string, string>> CellSpaces, bool AnyAssigned, bool HasStair)
    {
        /// <summary>The cut storeys (stage 6), built by the shell beside the text: <c>{label: {storeyId, walls, rooms, floor}}</c> (the build's <c>rules.raw</c>).</summary>
        public JsonObject Raw { get; init; } = new();
        /// <summary>The double heights' openings by storey label (stage 7): <c>{label: [loop…]}</c> (the build's <c>rules.voids</c>).</summary>
        public JsonObject Voids { get; init; } = new();
        /// <summary>
        /// The grid storeys whose storey below is a cut one, by label: <c>{label: {below, terraces: [{key, loop, area, open}]}}</c>
        /// (the build's <c>rules.below</c>): their terraces against that storey, not the grid storey before them in the text.
        /// </summary>
        public JsonObject Below { get; init; } = new();
        /// <summary>The attic storeys' tops by label (decision 3755): what each room built there carries (<see cref="ClearHeights.Key"/>), the build's <c>rules.clearHeights</c>.</summary>
        public JsonObject Attic { get; init; } = new();
    }

    /// <summary>
    /// The text a shell builds from. Throws when a storey is not orthogonal (stage 6) or the shell has no footprint.
    /// <paramref name="extra"/>: lines added at the end (a notebook cell's needs and edges, stage 5).
    /// </summary>
    public static Result Text(ShellRead read, IReadOnlyList<string>? extra = null)
    {
        if (read.Storeys.Count == 0) throw new CommandException(read.Problems.FirstOrDefault() ?? "The shell has no footprint on any storey.");
        var sb = new StringBuilder();
        sb.Append("title: ").Append(read.Name).Append('\n');
        // The module: 10 cm unless a corner or a knife is off it.
        var coords = read.Storeys.SelectMany(s => s.Grid is { } g ? g.Xs.Concat(g.Ys) : []).ToList();
        static bool On(IEnumerable<double> v, double m) => v.All(x => Math.Abs(x / m - Math.Round(x / m)) < 1e-6);
        if (!On(coords, 0.1)) sb.Append(On(coords, 0.01) ? "module: 0.01\n" : "module: 0.001\n");
        // The axes, those the text can name.
        var ax = read.AxesX.Where(a => ShellKnives.Writable(a.Name)).ToList();
        var ay = read.AxesY.Where(a => ShellKnives.Writable(a.Name)).ToList();
        if (ax.Count > 0) sb.Append("x: ").Append(string.Join(", ", ax.Select(a => $"{a.Name}={ShellKnives.Num(a.At)}"))).Append('\n');
        if (ay.Count > 0) sb.Append("y: ").Append(string.Join(", ", ay.Select(a => $"{a.Name}={ShellKnives.Num(a.At)}"))).Append('\n');

        // The programme: the shell's own entries (stage 4), then a room per unassigned cell.
        var programme = ShellRooms.Programme(read.Spec);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var cellSpaces = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var unassigned = new List<(string Id, string Name)>();
        var anyAssigned = false;
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            var map = cellSpaces[s.Storey.Id] = new(StringComparer.Ordinal);
            var only = s.Cells.Count == 1 && s.Cells[0].Space == null;
            var voidCells = (read.Spec["voids"]?[s.Storey.Id] as JsonArray)?.Select(x => (string?)x).ToHashSet() ?? [];
            foreach (var c in s.Cells)
            {
                // A double height (stage 7): the cell is the room below rising through; no room of its own, a void in the floor.
                if (voidCells.Contains(c.Id)) { var vid = $"v{i + 1}_" + Regex.Replace(c.Id, @"[^A-Za-z0-9]", "_"); map[c.Id] = vid; unassigned.Add((vid, "Void")); continue; }
                if (c.Space is { } sp && programme.Any(p => p.Id == sp)) { map[c.Id] = sp; used.Add(sp); anyAssigned = true; continue; }
                var id = UnassignedId(i, c.Id, only);
                map[c.Id] = id;
                unassigned.Add((id, only ? s.Storey.Name : c.Id));
            }
        }
        foreach (var p in programme) sb.Append(LayoutText.Entry(p)).Append('\n');
        foreach (var (id, name) in unassigned) sb.Append(id).Append(" = room \"").Append(name.Replace("\"", "'")).Append("\"\n");

        var storeys = new JsonObject();
        var fix = new List<(string, char, double)>();
        var raw = new JsonObject();
        var below = new JsonObject();
        var voidEdges = new List<string>();
        var voidLoops = new JsonObject();
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            var label = Label(i);
            storeys[label] = s.Storey.Id;
            if (s.Grid == null)
            {
                // A cut storey (a leaning side, a diagonal knife): its walls, rooms and floor given to the build as they are.
                raw[label] = ShellRaw.Of(read, i, label, cellSpaces[s.Storey.Id], programme);
                continue;
            }
            var g = s.Grid;
            // A grid storey over a cut one: its terraces against that storey (the text knows only the grid storeys).
            if (i > 0 && read.Storeys[i - 1].Grid == null)
                below[label] = new JsonObject { ["below"] = Label(i - 1), ["terraces"] = ShellRaw.TerracesOf(s, label) };
            // Lines Adjust keeps: the footprint's sides (the body is the source), the axes, the knives at a notebook's value.
            foreach (var r in s.Rings)
                for (var k = 0; k < r.Points.Count; k++)
                {
                    var (a, b) = (r.Points[k], r.Points[(k + 1) % r.Points.Count]);
                    if (Math.Abs(a.X - b.X) < 1e-6) fix.Add((label, 'x', a.X)); else fix.Add((label, 'y', a.Y));
                }
            foreach (var k in s.Knives.Where(k => k.Kind is "axis" or "value" or "ref" || k.Locked)) fix.Add((label, k.Dir, k.At));
            var map = cellSpaces[s.Storey.Id];
            var lab = new string?[g.Nx, g.Ny];
            for (var x = 0; x < g.Nx; x++)
                for (var y = 0; y < g.Ny; y++)
                    lab[x, y] = g.Cell[x, y] >= 0 ? map[s.Cells[g.Cell[x, y]].Id] : null;
            string PX(int i2) => Pos('x', g.Xs[i2], s, read);
            string PY(int j2) => Pos('y', g.Ys[j2], s, read);
            // The voids: a railing round each (toward the rooms beside it on this storey), an opening in this storey's floor.
            var voidsHere = s.Cells.Where(c => map[c.Id].StartsWith($"v{i + 1}_", StringComparison.Ordinal)).ToList();
            if (voidsHere.Count > 0)
            {
                var others = new SortedSet<string>(StringComparer.Ordinal);
                for (var x = 0; x < g.Nx; x++)
                    for (var y = 0; y < g.Ny; y++)
                    {
                        if (lab[x, y] is not { } me || !me.StartsWith($"v{i + 1}_", StringComparison.Ordinal)) continue;
                        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                            if (x + dx >= 0 && x + dx < g.Nx && y + dy >= 0 && y + dy < g.Ny && lab[x + dx, y + dy] is { } o && o != me) others.Add($"{me}|{o}");
                    }
                foreach (var pair in others) voidEdges.Add($"{label} edge {pair}: railing");
                voidLoops[label] = new JsonArray([.. voidsHere.SelectMany(c => ShellFootprints.FromLoops(c.Rects.Select(r => (IReadOnlyList<Lapin.Geometry.Vec2>)new List<Lapin.Geometry.Vec2> { new(r.X1, r.Y1), new(r.X2, r.Y1), new(r.X2, r.Y2), new(r.X1, r.Y2) })))
                    .Where(r => !r.Hole).Select(r => (JsonNode)new JsonArray([.. r.Points.Select(q => (JsonNode)Pt(q))]))]);
            }
            var leaves = new List<string>();
            if (Tree(lab, 0, g.Nx, 0, g.Ny, PX, PY, leaves) is { } tree && leaves.Count == leaves.Distinct().Count())
                sb.Append(label).Append(" (").Append(PX(0)).Append("..").Append(PX(g.Nx)).Append(", ").Append(PY(0)).Append("..").Append(PY(g.Ny)).Append("): ").Append(tree).Append('\n');
            else
                foreach (var c in s.Cells)
                    foreach (var (x1, y1, x2, y2) in c.Rects)
                        sb.Append(label).Append(" + ").Append(map[c.Id]).Append(": ")
                          .Append(Pos('x', x1, s, read)).Append("..").Append(Pos('x', x2, s, read)).Append(", ")
                          .Append(Pos('y', y1, s, read)).Append("..").Append(Pos('y', y2, s, read)).Append('\n');
        }
        foreach (var line in voidEdges) sb.Append(line).Append('\n');
        foreach (var line in ShellRooms.Lines(read, read.Storeys.Where(x => x.Grid == null).Select(x => x.Storey.Id).ToHashSet())) sb.Append(line).Append('\n');
        if (extra != null) foreach (var line in extra) sb.Append(line).Append('\n');
        // The attic storeys: the body's top over them, the limits and what a room's net area counts (Lapin's indicative rule unless the user's).
        var attic = new JsonObject();
        var (lo, hi) = ShellTops.Limits(read.Spec);
        var (cl, cr) = ShellTops.Counts(read.Spec);
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            if (s.Heights.Count == 0 || s.TopFaces.Count == 0) continue;
            attic[Label(i)] = new JsonObject
            {
                ["level"] = s.Storey.Num("elevation"), ["height"] = s.Storey.Num("height", 3), ["low"] = lo, ["high"] = hi,
                ["count"] = new JsonObject { ["low"] = cl, ["reduced"] = cr }, ["indicative"] = read.Spec["attic"] == null,
                ["faces"] = ClearHeights.ToJson(s.TopFaces),
            };
        }
        var inputs = read.Spec["inputs"]?.DeepClone() as JsonObject ?? new JsonObject();
        return new Result(sb.ToString(), storeys, inputs, fix, cellSpaces, anyAssigned, programme.Any(p => p.Kind == SpaceKinds.Stair && used.Contains(p.Id))) { Raw = raw, Voids = voidLoops, Attic = attic, Below = below };
    }

    static JsonArray Pt(Lapin.Geometry.Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));

    /// <summary>A position on a storey as the text writes it: a knife's reference when one lies there, an axis's name, else metres.</summary>
    static string Pos(char dir, double v, ShellStorey s, ShellRead read)
    {
        foreach (var k in s.Knives.Where(k => k.Dir == dir && Math.Abs(k.At - v) < 1e-6).OrderBy(k => k.Auto ? 0 : k.Kind == "free" ? 9 : 1))
            if (k.Kind != "free" && (k.Axis == null || ShellKnives.Writable(k.Axis))) return k.Ref;
        var axes = dir == 'x' ? read.AxesX : read.AxesY;
        if (axes.FirstOrDefault(a => Math.Abs(a.At - v) < 1e-6 && ShellKnives.Writable(a.Name)) is { Name: { } n }) return n;
        return ShellKnives.Num(v);
    }

    /// <summary>
    /// A guillotine cut tree of a storey's labelled squares (null: empty), or null when it is none: every line no space crosses cut
    /// at once, across x first, then the same within each part. A space in two leaves (<paramref name="leaves"/> says so) is written
    /// as blocks instead.
    /// </summary>
    static string? Tree(string?[,] lab, int i0, int i1, int j0, int j1, Func<int, string> px, Func<int, string> py, List<string> leaves)
    {
        var first = lab[i0, j0];
        var same = true;
        for (var i = i0; i < i1 && same; i++) for (var j = j0; j < j1 && same; j++) if (lab[i, j] != first) same = false;
        if (same)
        {
            if (first != null) leaves.Add(first);
            return first ?? ".";
        }
        foreach (var dir in new[] { 'x', 'y' })
        {
            var cuts = new List<int>();
            var (a, b) = dir == 'x' ? (i0, i1) : (j0, j1);
            for (var c = a + 1; c < b; c++)
            {
                var ok = true;
                if (dir == 'x') { for (var j = j0; j < j1 && ok; j++) if (lab[c - 1, j] != null && lab[c - 1, j] == lab[c, j]) ok = false; }
                else { for (var i = i0; i < i1 && ok; i++) if (lab[i, c - 1] != null && lab[i, c - 1] == lab[i, c]) ok = false; }
                if (ok) cuts.Add(c);
            }
            if (cuts.Count == 0) continue;
            var parts = new List<string>();
            var edges = new List<int> { a };
            edges.AddRange(cuts);
            edges.Add(b);
            for (var k = 0; k + 1 < edges.Count; k++)
            {
                var sub = dir == 'x' ? Tree(lab, edges[k], edges[k + 1], j0, j1, px, py, leaves) : Tree(lab, i0, i1, edges[k], edges[k + 1], px, py, leaves);
                if (sub == null) return null;
                parts.Add(sub);
            }
            return $"{dir}@{string.Join(",", cuts.Select(c => dir == 'x' ? px(c) : py(c)))} [{string.Join(", ", parts)}]";
        }
        return null;
    }
}
