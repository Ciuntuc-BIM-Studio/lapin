using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// The shell's rooms (docs/plan-shell-volume.md §2.4, decision 3671; stage 4): a programme (as the space layout's: rooms, the
/// stair, outdoor spaces, each with its function and target net area), the cells given to its entries per storey (several cells
/// make one room: an L of two cells has no wall between them), the requirements (<c>need</c> lines) and the edges' roles. All of
/// it goes into the layout's text the shell writes, so the space layout's checks, Adjust and build run on it unchanged.
/// <para>Spec: <c>programme: [{id, kind?, function?, target?, name?, width?, ratio?, locked?, style?}]</c>, <c>assign:
/// {storeyId: {cellId: spaceId}}</c>, <c>needs: ["kitchen ~ living", …]</c> (a need line without <c>need</c>), <c>edges:
/// [{storeyId, a, b, role}]</c> (the pieces between two spaces, or a space and <c>outside</c>).</para>
/// </summary>
public static class ShellRooms
{
    static readonly Regex IdRx = new(@"^[\p{L}_][\p{L}\p{N}_-]*$");

    /// <summary>The programme, assignments, needs and edges of a spec checked (into <paramref name="o"/>).</summary>
    public static void Check(JsonObject given, JsonObject o, IModelView m)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        if (given["programme"] is JsonArray programme && programme.Count > 0)
        {
            var list = new JsonArray();
            foreach (var n in programme)
            {
                var p = CheckEntry(n);
                if (!ids.Add((string)p["id"]!)) throw new CommandException($"The programme has {(string)p["id"]!} twice.");
                list.Add((JsonNode)p);
            }
            o["programme"] = list;
        }
        if (given["assign"] is JsonObject assign)
        {
            var ao = new JsonObject();
            foreach (var (storeyId, cells) in assign)
            {
                if (m.Get(storeyId) is not { Class: IfcClass.BuildingStorey } || cells is not JsonObject co) continue;
                var so = new JsonObject();
                foreach (var (cell, space) in co)
                    if ((string?)space is { Length: > 0 } sp && ids.Contains(sp)) so[cell] = sp; // an entry taken away takes its cells back
                if (so.Count > 0) ao[storeyId] = so;
            }
            if (ao.Count > 0) o["assign"] = ao;
        }
        if (given["needs"] is JsonArray needs && needs.Count > 0)
        {
            var list = new JsonArray();
            foreach (var n in needs)
            {
                var line = ((string?)n ?? "").Trim();
                if (line.StartsWith("need ", StringComparison.OrdinalIgnoreCase)) line = line[5..].Trim();
                if (line.Length == 0) continue;
                var diags = new List<LayoutDiagnostic>();
                if (LayoutText.ParseNeed(line, 0, diags) is not { } need) throw new CommandException(diags.FirstOrDefault()?.Message ?? $"„{line}” is not a requirement.");
                list.Add((JsonNode)need.ToString());
            }
            if (list.Count > 0) o["needs"] = list;
        }
        if (given["edges"] is JsonArray edges && edges.Count > 0)
        {
            var list = new JsonArray();
            foreach (var e in edges.OfType<JsonObject>())
            {
                var (sid, a, b, role) = ((string?)e["storeyId"], (string?)e["a"], (string?)e["b"], ((string?)e["role"])?.ToLowerInvariant());
                if (sid == null || m.Get(sid) is not { Class: IfcClass.BuildingStorey }) continue;
                if (role == null || !SegmentRoles.All.Contains(role)) throw new CommandException($"An edge's role is one of {string.Join(", ", SegmentRoles.All)}.");
                // A piece of a line (the segment brush without Shift): {storeyId, dir, at, from, to, role}, in metres.
                // A piece of a leaning line (a cut storey's leaning side or diagonal knife): {storeyId, p, q, role}, two points on it.
                if (Piece(e) is { } piece) { piece["storeyId"] = sid; piece["role"] = role; list.Add((JsonNode)piece); continue; }
                if (a == null || b == null) throw new CommandException("An edge is {storeyId, a, b, role} (the whole boundary between two spaces), {storeyId, dir, at, from, to, role} (a piece of a line) or {storeyId, p, q, role} (a piece between two points of a line).");
                list.Add((JsonNode)new JsonObject { ["storeyId"] = sid, ["a"] = a, ["b"] = b, ["role"] = role });
            }
            if (list.Count > 0) o["edges"] = list;
        }
        if ((string?)given["style"] is { Length: > 0 } style) o["style"] = style;
    }

    static JsonObject CheckEntry(JsonNode? n)
    {
        if (n is not JsonObject e) throw new CommandException("A programme entry is {id, kind?, function?, target?, name?}.");
        var id = ((string?)e["id"])?.Trim() ?? "";
        if (!IdRx.IsMatch(id)) throw new CommandException($"„{id}” is not a room's id: a letter, then letters, digits, _ or -.");
        if (Regex.IsMatch(id, @"^(u\d+_|body\d+$)")) throw new CommandException($"„{id}” is kept for the cells no room is given (u1_…, body1).");
        var kind = ((string?)e["kind"])?.ToLowerInvariant() ?? SpaceKinds.Room;
        if (!SpaceKinds.All.Contains(kind)) throw new CommandException($"A space is a {string.Join(", ", SpaceKinds.All)}, not „{kind}”.");
        var o = new JsonObject { ["id"] = id, ["kind"] = kind };
        if (((string?)e["function"])?.Trim() is { Length: > 0 } f)
        {
            if (!Regex.IsMatch(f, @"^\S+$")) throw new CommandException("A function is one word (Living, Bedroom, terrace).");
            if (kind == SpaceKinds.Outdoor && !SpaceKinds.OutdoorKinds.Contains(f.ToLowerInvariant())) throw new CommandException($"An outdoor space is a {string.Join(", ", SpaceKinds.OutdoorKinds)}.");
            o["function"] = kind == SpaceKinds.Outdoor ? f.ToLowerInvariant() : f;
        }
        foreach (var k in new[] { "target", "width", "ratio" })
            if (Json.Number(e[k]) is { } v) { if (!(v > 0)) throw new CommandException($"{k} is a positive number."); o[k] = Math.Round(v, 4); }
        if (((string?)e["name"])?.Trim() is { Length: > 0 } name) o["name"] = name.Replace("\"", "'");
        if (e["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var locked) && locked) o["locked"] = true;
        if (((string?)e["style"])?.Trim() is { Length: > 0 } st) o["style"] = st;
        return o;
    }

    /// <summary>The shell's programme entries, as the space layout reads them.</summary>
    public static List<LayoutSpace> Programme(JsonObject spec) =>
        [.. (spec["programme"] as JsonArray ?? []).OfType<JsonObject>().Select(e => new LayoutSpace(
            (string)e["id"]!, (string?)e["kind"] ?? SpaceKinds.Room, (string?)e["function"], Json.Number(e["target"]), (string?)e["name"], 0,
            MinWidth: Json.Number(e["width"]), MaxRatio: Json.Number(e["ratio"]), Locked: e["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var b) && b) { Style = (string?)e["style"] })];

    /// <summary>The lines the shell adds after its storeys: its needs and edges.</summary>
    public static IEnumerable<string> Lines(ShellRead read, IReadOnlySet<string>? cut = null)
    {
        foreach (var n in (read.Spec["needs"] as JsonArray ?? []).Select(x => (string?)x).Where(x => x is { Length: > 0 })) yield return "need " + n;
        var labels = read.Storeys.Select((s, i) => (s.Storey.Id, Label: ShellLayout.Label(i))).ToDictionary(x => x.Id, x => x.Label);
        foreach (var e in (read.Spec["edges"] as JsonArray ?? []).OfType<JsonObject>())
            // A cut storey's edges are the shell's own (ShellRaw): the text has no such storey. A piece between two points of a
            // leaning line is a cut storey's only (a grid storey has no leaning line): the text has none.
            if (labels.TryGetValue((string?)e["storeyId"] ?? "", out var label) && cut?.Contains((string?)e["storeyId"] ?? "") != true && e["p"] == null)
                yield return EdgeLine(e) is { } piece
                    ? $"{label} edge {(string)piece["dir"]!}={ShellKnives.Num((double)piece["at"]!)} {ShellKnives.Num((double)piece["from"]!)}..{ShellKnives.Num((double)piece["to"]!)}: {(string?)e["role"]}"
                    : $"{label} edge {(string?)e["a"]}|{(string?)e["b"]}: {(string?)e["role"]}";
    }

    /// <summary>
    /// A piece edge read in either form, made one: <c>{dir, at, from, to}</c> (<see cref="EdgeLine"/>), or <c>{p: [x, y], q: [x, y]}</c>
    /// two points of a line (rounded to the millimetre, <c>p</c> the lower in x, then y), which on the axes is written as a line's
    /// piece (<c>{dir, at, from, to}</c>), so the grid storeys' text reads it. Null when the edge names two spaces instead. Why two
    /// points for a leaning line: a cut storey's leaning lines are its footprint's sides and its diagonal knives, which have no single
    /// coordinate, no id that survives a change of the footprint (a side's id is renumbered), and are picked in plan as points.
    /// </summary>
    public static JsonObject? Piece(JsonObject e)
    {
        if (EdgeLine(e) is { } line) return line;
        if (e["p"] is not JsonArray || e["q"] is not JsonArray) return null;
        var (p, q) = (Args.PointOf(e["p"]), Args.PointOf(e["q"]));
        static double R(double v) => Math.Round(v, 3);
        (p, q) = (new Vec2(R(p.X), R(p.Y)), new Vec2(R(q.X), R(q.Y)));
        if (!double.IsFinite(p.X) || !double.IsFinite(p.Y) || !double.IsFinite(q.X) || !double.IsFinite(q.Y) || (q - p).Length < 1e-3)
            throw new CommandException("A piece of a line runs between two different points: p, q.");
        if (Math.Abs(p.X - q.X) < 1e-9) return EdgeLine(new JsonObject { ["dir"] = "x", ["at"] = p.X, ["from"] = p.Y, ["to"] = q.Y });
        if (Math.Abs(p.Y - q.Y) < 1e-9) return EdgeLine(new JsonObject { ["dir"] = "y", ["at"] = p.Y, ["from"] = p.X, ["to"] = q.X });
        if (q.X < p.X || (q.X == p.X && q.Y < p.Y)) (p, q) = (q, p);
        return new JsonObject { ["p"] = new JsonArray(p.X, p.Y), ["q"] = new JsonArray(q.X, q.Y) };
    }

    /// <summary>A piece (<see cref="Piece"/>'s form) as its two ends.</summary>
    public static (Vec2 P, Vec2 Q) PieceEnds(JsonObject piece)
    {
        if (piece["p"] is JsonArray) return (Args.PointOf(piece["p"]), Args.PointOf(piece["q"]));
        var (at, f, t) = ((double)piece["at"]!, (double)piece["from"]!, (double)piece["to"]!);
        return (string?)piece["dir"] == "x" ? (new Vec2(at, f), new Vec2(at, t)) : (new Vec2(f, at), new Vec2(t, at));
    }

    /// <summary>
    /// A piece edge read (<c>{dir: x | y, at, from, to}</c>, metres; <c>dir: x</c> a line at an x, as the layout's <c>edge x=…</c>):
    /// its fields rounded to the millimetre with <c>from</c> below <c>to</c>, or null when the edge names two spaces instead.
    /// </summary>
    public static JsonObject? EdgeLine(JsonObject e)
    {
        if ((string?)e["dir"] is not ("x" or "y") || Json.Number(e["at"]) is not { } at || Json.Number(e["from"]) is not { } f || Json.Number(e["to"]) is not { } t) return null;
        if (!double.IsFinite(at) || !double.IsFinite(f) || !double.IsFinite(t) || Math.Abs(t - f) < 1e-3) throw new CommandException("A piece of a line runs between two different positions: from, to.");
        static double R(double v) => Math.Round(v, 3);
        return new JsonObject { ["dir"] = (string)e["dir"]!, ["at"] = R(at), ["from"] = R(Math.Min(f, t)), ["to"] = R(Math.Max(f, t)) };
    }

    /// <summary>
    /// The edits of the Rooms step, pure (a spec in, a spec out): <c>room {id, kind?, function?, target?, name?, …}</c> adds an
    /// entry or changes one, <c>deleteRoom {id}</c> takes it away with its cells, <c>assign {storeyId, cells: [cellId…], space
    /// | null}</c> gives cells to an entry (null: unassigned), <c>needs {needs}</c>, <c>edge {storeyId, a, b | dir, at, from, to | p, q; role | null}</c>
    /// (the whole boundary between two spaces, or a piece of a line).
    /// Null when the op is none of these.
    /// </summary>
    public static JsonObject? Apply(JsonObject o, JsonObject op, ShellRead read)
    {
        switch ((string?)op["op"])
        {
            case "room":
            {
                var programme = o["programme"] as JsonArray ?? (JsonArray)(o["programme"] = new JsonArray());
                var id = ((string?)op["id"])?.Trim();
                if (string.IsNullOrEmpty(id)) id = NextId(programme, (string?)op["function"] ?? (string?)op["kind"] ?? "room");
                var entry = programme.OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id);
                var next = entry?.DeepClone() as JsonObject ?? new JsonObject { ["id"] = id };
                foreach (var k in new[] { "kind", "function", "target", "name", "width", "ratio", "locked", "style" })
                    if (op.ContainsKey(k)) { if (op[k] is null) next.Remove(k); else next[k] = op[k]!.DeepClone(); }
                var checkedEntry = CheckEntry(next);
                if (entry != null) programme[programme.IndexOf(entry)] = checkedEntry; else programme.Add((JsonNode)checkedEntry);
                return o;
            }
            case "deleteRoom":
            {
                var id = (string?)op["id"];
                var programme = o["programme"] as JsonArray ?? [];
                var entry = programme.OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id) ?? throw new CommandException("There is no such room in the programme.");
                programme.Remove(entry);
                if (programme.Count == 0) o.Remove("programme");
                if (o["assign"] is JsonObject assign)
                    foreach (var (_, cells) in assign.ToList())
                        if (cells is JsonObject co) foreach (var (c, sp) in co.ToList()) if ((string?)sp == id) co.Remove(c);
                return o;
            }
            case "assign":
            {
                var s = read.Storeys.FirstOrDefault(x => x.Storey.Id == (string?)op["storeyId"]) ?? throw new CommandException("The shell has no footprint on that storey.");
                var space = (string?)op["space"];
                if (space != null && !(o["programme"] as JsonArray ?? []).OfType<JsonObject>().Any(x => (string?)x["id"] == space))
                    throw new CommandException($"„{space}” is not in the shell's programme.");
                var assign = o["assign"] as JsonObject ?? (JsonObject)(o["assign"] = new JsonObject());
                var mine = assign[s.Storey.Id] as JsonObject ?? (JsonObject)(assign[s.Storey.Id] = new JsonObject());
                foreach (var c in (op["cells"] as JsonArray ?? throw new CommandException("Which cells? cells: [\"B.1\", …].")).Select(x => (string?)x))
                {
                    if (c == null || s.Cells.All(x => x.Id != c)) throw new CommandException($"There is no cell {c} on {s.Storey.Name}.");
                    if (space == null) mine.Remove(c); else mine[c] = space;
                }
                if (mine.Count == 0) assign.Remove(s.Storey.Id);
                if (assign.Count == 0) o.Remove("assign");
                return o;
            }
            case "attic":
            {
                var attic = o["attic"] as JsonObject ?? (JsonObject)(o["attic"] = new JsonObject());
                foreach (var k in new[] { "low", "high", "count" }) if (op.ContainsKey(k)) { if (op[k] is null) attic.Remove(k); else attic[k] = op[k]!.DeepClone(); }
                if (attic.Count == 0) o.Remove("attic");
                return o;
            }
            case "roofFromBody":
            {
                var proposal = read.Roof ?? throw new CommandException("The body's top is flat: it proposes no roof (set one in the rules, roof: {kind, pitch}).");
                var rules = o["rules"] as JsonObject ?? (JsonObject)(o["rules"] = new JsonObject());
                var roof = rules["roof"] as JsonObject ?? new JsonObject();
                roof["kind"] = (string?)proposal["kind"];
                roof["pitch"] = (double)proposal["pitch"]!;
                rules["roof"] = roof;
                return o;
            }
            case "void":
            {
                var s = read.Storeys.FirstOrDefault(x => x.Storey.Id == (string?)op["storeyId"]) ?? throw new CommandException("The shell has no footprint on that storey.");
                if (read.Storeys.IndexOf(s) == 0) throw new CommandException("A double height opens a storey's floor to the room below: the lowest storey has none below it.");
                var on = !(op["on"] is JsonValue ov && ov.TryGetValue<bool>(out var ob) && !ob);
                var voids = o["voids"] as JsonObject ?? (JsonObject)(o["voids"] = new JsonObject());
                var list = (voids[s.Storey.Id] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToList() ?? [];
                foreach (var c in (op["cells"] as JsonArray ?? throw new CommandException("Which cells?")).Select(x => (string?)x).OfType<string>())
                {
                    if (s.Cells.All(x => x.Id != c)) throw new CommandException($"There is no cell {c} on {s.Storey.Name}.");
                    list.Remove(c);
                    if (on) list.Add(c);
                }
                if (list.Count > 0) voids[s.Storey.Id] = new JsonArray([.. list.Select(x => (JsonNode)x)]); else voids.Remove(s.Storey.Id);
                if (voids.Count == 0) o.Remove("voids");
                return o;
            }
            case "style":
                if ((string?)op["style"] is { Length: > 0 } st) o["style"] = st; else o.Remove("style");
                return o;
            case "needs":
                if (op["needs"] is JsonArray needs && needs.Count > 0) o["needs"] = needs.DeepClone(); else o.Remove("needs");
                return o;
            case "edge":
            {
                var edges = o["edges"] as JsonArray ?? (JsonArray)(o["edges"] = new JsonArray());
                var (sid, a, b) = ((string?)op["storeyId"], (string?)op["a"], (string?)op["b"]);
                // A piece of a line (the brush), or the whole boundary between two spaces (Shift): the same target replaced.
                var piece = Piece(op);
                bool Same(JsonObject e) => piece != null
                    ? Piece(e) is { } p && JsonNode.DeepEquals(p, piece)
                    : Piece(e) == null && (((string?)e["a"] == a && (string?)e["b"] == b) || ((string?)e["a"] == b && (string?)e["b"] == a));
                foreach (var e in edges.OfType<JsonObject>().Where(e => (string?)e["storeyId"] == sid && Same(e)).ToList()) edges.Remove(e);
                if ((string?)op["role"] is { Length: > 0 } role)
                {
                    if (piece == null && (a == null || b == null)) throw new CommandException("Which boundary? a and b (two spaces), dir, at, from and to (a piece of a line), or p and q (a piece between two points of a line).");
                    var made = piece ?? new JsonObject { ["a"] = a, ["b"] = b };
                    made["storeyId"] = sid;
                    made["role"] = role;
                    edges.Add((JsonNode)made);
                }
                if (edges.Count == 0) o.Remove("edges");
                return o;
            }
            default:
                return null;
        }
    }

    static string NextId(JsonArray programme, string word)
    {
        var stem = Regex.Replace(word.ToLowerInvariant(), @"[^a-z0-9_]", "");
        if (stem.Length == 0 || !char.IsLetter(stem[0])) stem = "room";
        var taken = programme.OfType<JsonObject>().Select(x => (string?)x["id"]).ToHashSet();
        if (!taken.Contains(stem) && stem != "room") return stem;
        for (var i = 1; ; i++) if (!taken.Contains(stem + i.ToString(CultureInfo.InvariantCulture))) return stem + i.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The unassigned cells (§2.4: hatched in the editor, said in the checks) once a programme exists: one check per storey,
    /// level <c>shell</c>.
    /// </summary>
    public static IEnumerable<LayoutCheck> Unassigned(ShellRead read)
    {
        if (Programme(read.Spec).Count == 0) yield break;
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            var voids = (read.Spec["voids"]?[s.Storey.Id] as JsonArray)?.Select(x => (string?)x).ToHashSet() ?? [];
            var free = s.Cells.Where(c => c.Space == null && !voids.Contains(c.Id)).ToList();
            var area = free.Sum(c => c.Area);
            yield return new LayoutCheck($"cells on {s.Storey.Name}", "assigned", free.Count == 0,
                free.Count == 0 ? $"Every cell on {s.Storey.Name} is a room's." : $"{area.ToString("0.0", CultureInfo.InvariantCulture)} m² unassigned on {s.Storey.Name} ({string.Join(", ", free.Select(c => c.Id))}).",
                [.. free.Select(c => c.Id)], [ShellLayout.Label(i)], 0, "shell");
        }
    }
}
