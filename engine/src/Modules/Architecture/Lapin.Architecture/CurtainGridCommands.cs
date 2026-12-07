using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A curtain wall's own grid, "generate, then unlock" (forum topic 380, decision 1175, docs/plan-curtain-unlock.md, stage 1): the
/// commands that unlock it (the whole wall, or chosen lines, members and cells), move a grid line, add one (across the wall, or in
/// one cell only), remove one, merge cells and split them again, and give a line or the whole grid back to its type's rules; the
/// query the grid board and the grips read. Each command is one undo step. An edit is refused while what it changes is locked, and
/// refused when it could not stand (a line too close to another or past an edge, cells that would not make a rectangle).
/// </summary>
public static class CurtainGridCommands
{
    public static void Register(IModuleRegistry r)
    {
        // {id | ids, unlocked (default true), keys?}: without keys the whole wall is unlocked or locked again; with keys (u:3, v:a1,
        // mullion:2, panel:1:0) those alone. Locking keeps the edits: they stay, protected from a stray drag.
        r.Command("setCurtainGridLock", "Unlock curtain grid", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which curtain wall?");
            var unlocked = a["unlocked"] is not JsonValue uv || !uv.TryGetValue<bool>(out var u) || u;
            var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            foreach (var id in ids)
            {
                var w = Spatial.Require(ctx.Model, id, CurtainWalls.Class);
                var e = CurtainGridEdits.Of(w);
                if (keys.Count == 0) e = e with { Unlocked = unlocked, Unlock = unlocked ? e.Unlock : [] };
                else e = e with { Unlock = unlocked ? e.Unlock.Union(keys).ToList() : e.Unlock.Except(keys).ToList() };
                ctx.Replace(e.On(w));
            }
            return null;
        });

        // {id, dir (u along, v up), line (its label), at (from the start, or from the base, metres), anchor?}: the line moves there, the
        // panels either side of it with it. Kept as an edit from the edge it is nearer, or (forum topic 401, decision 1252) from the
        // anchor given (start, middle, end; up: base, middle, top), or the one the line was given before: a line kept from the middle
        // stays centred when the wall changes, and dragging it again only changes its offset.
        r.Command("moveCurtainGridLine", "Move grid line", (ctx, a) =>
        {
            var (w, e, dir, label) = Line(ctx, a);
            if (!e.Allows($"{dir}:{label}", dir == "u" ? $"mullion:{label}" : $"v:{label}")) throw Locked();
            var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
            var extent = Extent(l, dir);
            var (first, last) = CurtainGridEdits.Edges(dir);
            var list = e.Of(dir).ToList();
            var added = list.FindIndex(x => x.Op == "add" && x.Id == label);
            // A further division's line, or a division's end (decision 1253): named by its label.
            var divided = added < 0 && IsDivisionLine(label);
            var rule = added >= 0 || divided ? default : RuleIndex(ctx.Model, w, l, dir, label);
            var kept = added >= 0 ? list[added] : divided ? list.FirstOrDefault(x => x.Op == "move" && x.Line == label) : list.FirstOrDefault(x => x.Op == "move" && x.Line == null && LabelOf(x, first, rule.N) == rule.Index);
            var anchor = AnchorOf(a, dir) ?? kept?.Anchor;
            // `at` from the first edge; or `offset` from the anchor (the Grid board's field).
            var at = Json.Number(a["at"]) is { } x && double.IsFinite(x) ? x
                : Json.Number(a["offset"]) is { } o && double.IsFinite(o) && anchor != null ? new GridLineEdit("move", first, o, 1, null, anchor).PositionIn(dir, extent)
                : throw new CommandException("Where to? Give at, from the start (along) or the base (up).");
            var from = at <= extent / 2 ? first : last;
            var measured = GridLineEdit.Measured(dir, anchor ?? from, at, extent);
            if (added >= 0) list[added] = list[added] with { From = from, At = measured, Anchor = anchor };
            else if (divided)
            {
                list.RemoveAll(x => x.Op != "add" && x.Line == label);
                list.Add(new GridLineEdit("move", from, measured, 0, null, anchor, label));
            }
            else
            {
                var (index, n) = rule;
                list.RemoveAll(x => x.Op == "move" && x.Line == null && LabelOf(x, first, n) == index);
                list.Add(new GridLineEdit("move", from, measured, from == first ? index : n + 1 - index, null, anchor));
            }
            var next = e.With(dir, list);
            var (_, _, after) = CurtainWalls.LayoutWith(ctx.Model, w, next);
            var lines = dir == "u" ? after.U : after.V;
            var k = Enumerable.Range(0, lines.Count).FirstOrDefault(i => (dir == "u" ? after.UL(i) : after.VL(i)) == label, -1);
            if (k < 0 || Math.Abs(lines[k] - at) > 1e-6) throw new CommandException($"The line would come within a member's width of another line or an edge at {Numbers.Mm(at)} mm.");
            ctx.Replace(next.On(w));
            return null;
        });

        // {id, dir, at, cell?}: a line of the user's own at `at`, across the whole wall, or (cell: a cell's key) inside that cell only
        // (its other segments taken out, the cells there left whole). Returns its label (a1, a2…).
        r.Command("addCurtainGridLine", "Add grid line", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
            var e = CurtainGridEdits.Of(w);
            var dir = Dir(a);
            var cellKey = (string?)a["cell"];
            if (!(cellKey != null ? e.Allows(cellKey) : e.Unlocked)) throw Locked();
            if (dir == "u" && CurtainWalls.ProfileOf(ctx.Model, w) != null) throw new CommandException("Under a drawn boundary a line along is added once the boundary is flat again (stage 1): move a line instead.");
            var at = Json.Number(a["at"]) is { } x && double.IsFinite(x) ? x : throw new CommandException("Where? Give at, from the start (along) or the base (up).");
            var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
            var cell = cellKey != null ? CellsOf(l).FirstOrDefault(c => c.Key == cellKey) : null;
            if (cellKey != null && cell == null) throw new CommandException($"The curtain wall has no cell „{cellKey}”.");
            var (lines, labels) = dir == "u" ? (l.U, Labels(l, "u")) : (l.V, Labels(l, "v"));
            if (cell != null)
            {
                var (lo, hi) = dir == "u" ? (l.U[cell.I0], l.U[cell.I1 + 1]) : (l.V[cell.J0], l.V[cell.J1 + 1]);
                if (!(at > lo + 1e-6 && at < hi - 1e-6)) throw new CommandException($"The line is outside the cell {cellKey}: between {Numbers.Mm(lo)} and {Numbers.Mm(hi)} mm.");
            }
            var extent = Extent(l, dir);
            var (first, last) = CurtainGridEdits.Edges(dir);
            var from = at <= extent / 2 ? first : last;
            var anchor = AnchorOf(a, dir);
            var id = $"a{e.Next}";
            var next = e.With(dir, e.Of(dir).Append(new GridLineEdit("add", from, GridLineEdit.Measured(dir, anchor ?? from, at, extent), 0, id, anchor)).ToList()) with { Next = e.Next + 1 };
            // The bay or row it parts: its merges go to both parts.
            var split = Enumerable.Range(0, lines.Count - 1).First(i => at >= lines[i] - 1e-9 && at < lines[i + 1]);
            var gaps = next.Gaps.ToList();
            var parted = labels[split];
            foreach (var g in next.Gaps)
            {
                var p = g.Split(':');
                if (p.Length != 3) continue;
                if (dir == "u" && p[0] == "transom" && p[1] == parted) gaps.Add($"transom:{id}:{p[2]}");
                if (dir == "v" && p[0] == "mullion" && p[2] == parted) gaps.Add($"mullion:{p[1]}:{id}");
            }
            // In one cell only: its segments in every other row (column) taken out.
            if (cell != null)
            {
                if (dir == "u") { for (var j = 0; j + 1 < l.V.Count; j++) if (j < cell.J0 || j > cell.J1) gaps.Add($"mullion:{id}:{l.VL(j)}"); }
                else { for (var i = 0; i + 1 < l.U.Count; i++) if (i < cell.I0 || i > cell.I1) gaps.Add($"transom:{l.UL(i)}:{id}"); }
            }
            next = next with { Gaps = gaps.Distinct().ToList() };
            var (_, _, after) = CurtainWalls.LayoutWith(ctx.Model, w, next);
            if (!Labels(after, dir).Contains(id)) throw new CommandException($"The line at {Numbers.Mm(at)} mm would come within a member's width of another line or an edge.");
            if ((after.Waiting?.Count ?? 0) > (l.Waiting?.Count ?? 0)) throw new CommandException(after.Waiting![^1]);
            ctx.Replace(next.On(w));
            return new JsonObject { ["line"] = id };
        });

        // {id, dir, line}: a line the rules laid taken out (the cells either side of it become one across the wall), or a line the
        // user added taken away.
        r.Command("removeCurtainGridLine", "Remove grid line", (ctx, a) =>
        {
            var (w, e, dir, label) = Line(ctx, a);
            if (!e.Allows($"{dir}:{label}", dir == "u" ? $"mullion:{label}" : $"v:{label}")) throw Locked();
            var list = e.Of(dir).ToList();
            var gaps = e.Gaps.ToList();
            if (list.FindIndex(x => x.Op == "add" && x.Id == label) is var added and >= 0)
            {
                list.RemoveAt(added);
                gaps.RemoveAll(g => g.Split(':') is [_, var p1, var p2] && (dir == "u" ? p1 : p2) == label);
            }
            else if (IsDivisionLine(label))
            {
                if (dir == "u" && CurtainWalls.ProfileOf(ctx.Model, w) != null) throw new CommandException("Under a drawn boundary a line along is removed once the boundary is flat again (stage 1).");
                var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
                var (first, last) = CurtainGridEdits.Edges(dir);
                var pos = dir == "u" ? l.U[Labels(l, dir).IndexOf(label)] : l.V[Labels(l, dir).IndexOf(label)];
                list.RemoveAll(x => x.Op != "add" && x.Line == label);
                list.Add(new GridLineEdit("remove", pos <= Extent(l, dir) / 2 ? first : last, 0, 0, null, null, label));
                gaps.RemoveAll(g => g.Split(':') is [_, var p1, var p2] && (dir == "u" ? p1 : p2) == label);
            }
            else
            {
                if (dir == "u" && CurtainWalls.ProfileOf(ctx.Model, w) != null) throw new CommandException("Under a drawn boundary a line along is removed once the boundary is flat again (stage 1).");
                var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
                var (index, n) = RuleIndex(ctx.Model, w, l, dir, label);
                var (first, last) = CurtainGridEdits.Edges(dir);
                var pos = dir == "u" ? l.U[Labels(l, dir).IndexOf(label)] : l.V[Labels(l, dir).IndexOf(label)];
                var from = pos <= Extent(l, dir) / 2 ? first : last;
                list.RemoveAll(x => x.Op != "add" && x.Line == null && LabelOf(x, first, n) == index);
                list.Add(new GridLineEdit("remove", from, 0, from == first ? index : n + 1 - index));
                gaps.RemoveAll(g => g.Split(':') is [_, var p1, var p2] && (dir == "u" ? p1 : p2) == label);
            }
            ctx.Replace((e.With(dir, list) with { Gaps = gaps }).On(w));
            return null;
        });

        // {id, keys (cells)}: the cells and every cell between them become one: the member segments inside the rectangle they span
        // taken out. Refused when that rectangle would cut a merged cell. Returns the merged cell's key (its first bay's, first row's).
        r.Command("mergeCurtainCells", "Merge curtain cells", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
            var e = CurtainGridEdits.Of(w);
            var keys = Keys(a);
            if (!e.Unlocked && !keys.All(k => e.Unlock.Contains(k))) throw Locked();
            var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
            var cells = Chosen(l, keys);
            var (i0, i1, j0, j1) = (cells.Min(c => c.I0), cells.Max(c => c.I1), cells.Min(c => c.J0), cells.Max(c => c.J1));
            var profiled = CurtainWalls.ProfileOf(ctx.Model, w) != null;
            if (profiled && i0 != i1) throw new CommandException("Under a drawn boundary cells merge up and down in their bay (stage 1).");
            var gaps = e.Gaps.ToList();
            for (var i = i0 + 1; i <= i1; i++) for (var j = j0; j <= j1; j++) gaps.Add($"mullion:{l.UL(i)}:{l.VL(j)}");
            for (var i = i0; i <= i1; i++) for (var j = j0 + 1; j <= j1; j++) gaps.Add($"transom:{l.UL(i)}:{l.VL(j)}");
            var next = e with { Gaps = gaps.Distinct().ToList() };
            var (_, _, after) = CurtainWalls.LayoutWith(ctx.Model, w, next);
            if ((after.Waiting?.Count ?? 0) > (l.Waiting?.Count ?? 0)) throw new CommandException("Those cells do not merge into a rectangle: the rectangle they span would cut a merged cell.");
            ctx.Replace(next.On(w));
            return new JsonObject { ["key"] = $"panel:{l.UL(i0)}:{l.VL(j0)}" };
        });

        // {id, keys (cells), open (default true)}: the member segments between the cells chosen (inside the rectangle they span) left out with
        // the cells kept apart, each panel running to the grid line (decision 1227, Revit's segment with no mullion or transom); open false:
        // their members back. Returns how many segments it changed.
        r.Command("setCurtainSegments", "Leave out curtain members", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
            var e = CurtainGridEdits.Of(w);
            var keys = Keys(a);
            if (!e.Unlocked && !keys.All(k => e.Unlock.Contains(k))) throw Locked();
            var open = a["open"] is not JsonValue ov || !ov.TryGetValue<bool>(out var o) || o;
            var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
            var cells = Chosen(l, keys);
            var (i0, i1, j0, j1) = (cells.Min(c => c.I0), cells.Max(c => c.I1), cells.Min(c => c.J0), cells.Max(c => c.J1));
            var segments = new List<string>();
            for (var i = i0 + 1; i <= i1; i++) for (var j = j0; j <= j1; j++) segments.Add($"mullion:{l.UL(i)}:{l.VL(j)}");
            for (var i = i0; i <= i1; i++) for (var j = j0 + 1; j <= j1; j++) segments.Add($"transom:{l.UL(i)}:{l.VL(j)}");
            // A merged cell's own inside has no member to leave out.
            segments.RemoveAll(e.Gaps.Contains);
            if (segments.Count == 0) throw new CommandException("Choose two cells or more side by side or one over the other: the members between them are left out.");
            var list = open ? e.Open.Union(segments).ToList() : e.Open.Except(segments).ToList();
            var next = e with { Open = list };
            var (_, _, after) = CurtainWalls.LayoutWith(ctx.Model, w, next);
            if ((after.Waiting?.Count ?? 0) > (l.Waiting?.Count ?? 0)) throw new CommandException(after.Waiting![^1]);
            ctx.Replace(next.On(w));
            return new JsonObject { ["segments"] = segments.Count };
        });

        // {id | ids, corners: [startBottom, startTop, endBottom, endTop] (those that run over; the rest as before)}: at each corner named the
        // bottom or top member runs over the end mullion to its grid line and the mullion stops at its face (decision 1227, Revit's corner
        // join); none named: every end mullion runs the whole height again, as by default.
        r.Command("setCurtainCorners", "Curtain wall corners", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which curtain wall?");
            var corners = (a["corners"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
            if (corners.FirstOrDefault(c => !CurtainGridEdits.CornerNames.Contains(c)) is { } bad)
                throw new CommandException($"„{bad}” is not a corner: {string.Join(", ", CurtainGridEdits.CornerNames)}.");
            foreach (var id in ids)
            {
                var w = Spatial.Require(ctx.Model, id, CurtainWalls.Class);
                if (corners.Count > 0 && !CurtainWalls.SpecOf(ctx.Model, w).Edge) throw new CommandException("A curtain wall without edge members has no corners to join.");
                ctx.Replace((CurtainGridEdits.Of(w) with { Corners = [.. CurtainGridEdits.CornerNames.Where(corners.Contains)] }).On(w));
            }
            return null;
        });

        // {id, keys (merged cells)}: each merged cell parted again into the cells of the grid, its members back.
        r.Command("splitCurtainCells", "Split curtain cells", (ctx, a) =>
        {
            var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
            var e = CurtainGridEdits.Of(w);
            var keys = Keys(a);
            if (!e.Unlocked && !keys.All(k => e.Unlock.Contains(k))) throw Locked();
            var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
            var gaps = e.Gaps.ToList();
            foreach (var c in Chosen(l, keys))
            {
                for (var i = c.I0 + 1; i <= c.I1; i++) for (var j = c.J0; j <= c.J1; j++) gaps.Remove($"mullion:{l.UL(i)}:{l.VL(j)}");
                for (var i = c.I0; i <= c.I1; i++) for (var j = c.J0 + 1; j <= c.J1; j++) gaps.Remove($"transom:{l.UL(i)}:{l.VL(j)}");
            }
            ctx.Replace((e with { Gaps = gaps }).On(w));
            return null;
        });

        // {id | ids, u?, v? (a direction's divisions as a type's spec holds them: the first's rule with its further `divisions`; null:
        // that direction's own copy dropped, the type's again; left out: as it is)}: the wall's own divisions (forum topic 401, decision 1253, D3),
        // changed on that wall alone once its whole grid is unlocked. A copy is the wall's: later changes to the type's divisions do not
        // reach it (the plan's recommended answer to question 3); Reset grid gives the type's back.
        r.Command("setCurtainDivisions", "Curtain grid divisions", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which curtain wall?");
            foreach (var id in ids)
            {
                var w = Spatial.Require(ctx.Model, id, CurtainWalls.Class);
                var e = CurtainGridEdits.Of(w);
                if (!e.Unlocked && (a["u"] is JsonObject || a["v"] is JsonObject)) throw new CommandException("A curtain wall takes divisions of its own once its whole grid is unlocked.");
                var typeSpec = CurtainWalls.SpecOf(ctx.Model, ctx.Model.RelatingOf(w.Id, IfcClass.RelDefinesByType) ?? throw new CommandException("The curtain wall has no type."));
                CurtainGrid? Own(string dir, CurtainGrid? was, CurtainGrid typeGrid)
                {
                    if (a[dir] is JsonObject g)
                    {
                        var grid = CurtainGrid.From(g, typeGrid);
                        if (grid.Problem() is { } problem) throw new CommandException(problem);
                        return grid;
                    }
                    // Named as null: the type's again; not named: as it was.
                    return a.ContainsKey(dir) ? null : was;
                }
                var next = e with { OwnU = Own("u", e.OwnU, typeSpec.U), OwnV = Own("v", e.OwnV, typeSpec.V) };
                var (spec, c, after) = CurtainWalls.LayoutWith(ctx.Model, w, next);
                if (CurtainWalls.Fit(spec, after, c.Length) is { } bad) throw new CommandException(bad);
                ctx.Replace(next.On(w));
            }
            return null;
        });

        // {ids, dir?, line?}: the grid given back to its type's rules: one line's edits (dir and line), else every edit of the wall.
        // The lock is left as it is.
        r.Command("resetCurtainGrid", "Reset curtain grid", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Which curtain wall?");
            foreach (var id in ids)
            {
                var w = Spatial.Require(ctx.Model, id, CurtainWalls.Class);
                var e = CurtainGridEdits.Of(w);
                // The whole grid back: its edits, and its own divisions (decision 1253) for its type's.
                if ((string?)a["line"] is not { } label) { ctx.Replace((e with { U = [], V = [], Gaps = [], Open = [], Corners = [], OwnU = null, OwnV = null }).On(w)); continue; }
                var dir = Dir(a);
                var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
                var list = e.Of(dir).ToList();
                if (list.Any(x => x.Op == "add" && x.Id == label)) list.RemoveAll(x => x.Op == "add" && x.Id == label);
                else if (list.Any(x => x.Op != "add" && x.Line == label)) list.RemoveAll(x => x.Op != "add" && x.Line == label);
                else if (int.TryParse(label, out _) && Labels(l, dir).Contains(label))
                {
                    var (index, n) = RuleIndex(ctx.Model, w, l, dir, label);
                    list.RemoveAll(x => x.Op != "add" && x.Line == null && LabelOf(x, CurtainGridEdits.Edges(dir).First, n) == index);
                }
                else throw new CommandException($"The curtain wall has no line {dir}:{label}.");
                ctx.Replace(e.With(dir, list).On(w));
            }
            return null;
        });

        // The grid as laid, for the grid board and the grips: its lines (place, label, kind: edge, rule, moved, added), its cells (key,
        // the bays and rows they span, merged or not, their rectangle), the lock, and the edits that wait.
        r.Query("curtainGrid", (q, a) =>
        {
            var w = Spatial.Require(q.Model, (string?)a["id"], CurtainWalls.Class);
            var e = CurtainGridEdits.Of(w);
            var (_, c, l) = CurtainWalls.LayoutOf(q.Model, w);
            JsonArray Lines(string dir, IReadOnlyList<double> at, Func<int, string> label, Func<int, string> kind) =>
                new(at.Select((x, i) =>
                {
                    var o = new JsonObject { ["at"] = Math.Round(x, 6), ["label"] = label(i), ["kind"] = kind(i) };
                    // The further division it belongs to (decision 1253), its id: the board names it on the line.
                    if (CurtainGrid.DivisionOf(label(i)) is { } division) o["division"] = division;
                    // What it is kept from (decision 1252): the anchor chosen, or the edge nearer; the board's From and offset.
                    if (i > 0 && i < at.Count - 1) { var (anchor, offset, chosen) = AnchorAt(e, dir, x, at[^1]); o["anchor"] = anchor; o["offset"] = Math.Round(offset, 6); if (chosen) o["anchored"] = true; }
                    return (JsonNode)o;
                }).ToArray());
            static JsonArray Poly(IEnumerable<(double U, double V)> pts) => new(pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.U, 6), Math.Round(p.V, 6))).ToArray());
            var profile = CurtainWalls.ProfileOf(q.Model, w, q.Services);
            // The wall's outline in elevation (forum topic 401): under a drawn boundary its base, then its top back from the end, so the
            // board draws the gable it is, not a rectangle; the cells above the last transom (panel:i:top) as the polygons they are.
            var outline = profile == null ? null : Poly(new[] { (0.0, 0.0), (c.Length, 0.0) }.Concat(Enumerable.Reverse(profile)));
            var tops = l.Pieces.Where(p => p.Role == "panel" && p.Key.EndsWith(":top", StringComparison.Ordinal) && p.Outline is { Count: >= 3 })
                .Select(p => (JsonNode)new JsonObject { ["key"] = p.Key, ["i0"] = p.I0, ["i1"] = p.I1 - 1, ["outline"] = Poly(p.Outline!.Select(q => (q.X, q.Y))) }).ToArray();
            var spec = CurtainWalls.SpecOf(q.Model, w);
            return new JsonObject
            {
                ["length"] = c.Length, ["height"] = l.V[^1],
                // The divisions laid (decision 1253): the wall's own copy, else its type's; which of them are the wall's own.
                ["divisions"] = new JsonObject { ["u"] = spec.U.ToJson(), ["v"] = spec.V.ToJson() },
                ["own"] = new JsonObject { ["u"] = e.OwnU != null, ["v"] = e.OwnV != null },
                ["memberWidths"] = new JsonObject { ["u"] = spec.Mullion.Width, ["v"] = spec.Transom.Width },
                ["profiled"] = profile != null,
                ["outline"] = outline,
                ["tops"] = new JsonArray(tops),
                ["unlocked"] = e.Unlocked, ["unlock"] = new JsonArray(e.Unlock.Select(k => (JsonNode)k).ToArray()),
                ["u"] = Lines("u", l.U, l.UL, l.UKind), ["v"] = Lines("v", l.V, l.VL, l.VKind),
                ["cells"] = new JsonArray(CellsOf(l).Select(x => (JsonNode)new JsonObject
                {
                    ["key"] = x.Key, ["i0"] = x.I0, ["i1"] = x.I1, ["j0"] = x.J0, ["j1"] = x.J1, ["merged"] = x.I1 > x.I0 || x.J1 > x.J0,
                    ["x0"] = l.U[x.I0], ["x1"] = l.U[x.I1 + 1], ["z0"] = l.V[x.J0], ["z1"] = l.V[Math.Min(x.J1 + 1, l.V.Count - 1)],
                }).ToArray()),
                ["edits"] = e.Edits,
                // The member segments left out with their cells apart, and the corners joined over the end mullion (decision 1227).
                ["open"] = new JsonArray(e.Open.Select(k => (JsonNode)k).ToArray()),
                ["corners"] = new JsonArray(e.Corners.Select(k => (JsonNode)k).ToArray()),
                ["waiting"] = new JsonArray((l.Waiting ?? []).Select(x => (JsonNode)x).ToArray()),
            };
        });
    }

    /// <summary>A cell of the grid as laid: its key, the bays (I0..I1) and rows (J0..J1) it spans.</summary>
    public sealed record GridCell(string Key, int I0, int I1, int J0, int J1);

    /// <summary>The cells of a layout: its panels in the grid (a cell under the boundary, panel:i:top, left out), by the bays and rows they span.</summary>
    public static List<GridCell> CellsOf(CurtainLayout l)
    {
        var o = new List<GridCell>();
        foreach (var p in l.Pieces)
        {
            if (p.Role != "panel" || p.Key.Split(':') is not [_, _, var row] || row == "top") continue;
            var j0 = Labels(l, "v").IndexOf(row);
            if (j0 < 0) continue;
            var j1 = j0;
            while (j1 + 2 < l.V.Count && l.V[j1 + 1] < p.Z1 - 1e-6) j1++;
            o.Add(new GridCell(p.Key, p.I0, p.I1 - 1, j0, j1));
        }
        return o;
    }

    static List<GridCell> Chosen(CurtainLayout l, List<string> keys)
    {
        var cells = CellsOf(l);
        return keys.Select(k => cells.FirstOrDefault(c => c.Key == k) ?? throw new CommandException($"The curtain wall has no cell „{k}”.")).ToList();
    }

    static List<string> Labels(CurtainLayout l, string dir) =>
        dir == "u" ? Enumerable.Range(0, l.U.Count).Select(l.UL).ToList() : Enumerable.Range(0, l.V.Count).Select(l.VL).ToList();

    static double Extent(CurtainLayout l, string dir) => dir == "u" ? l.U[^1] : l.V[^1];

    static int LabelOf(GridLineEdit e, string first, int n) => e.From == first ? e.Index : n + 1 - e.Index;

    /// <summary>The anchor a command names (decision 1252): start, middle or end along; base, middle or top up; none: null.</summary>
    static string? AnchorOf(JsonObject a, string dir)
    {
        if ((string?)a["anchor"] is not { } anchor) return null;
        var (first, last) = CurtainGridEdits.Edges(dir);
        return GridLineEdit.IsAnchor(dir, anchor) ? anchor : throw new CommandException($"Measure the line from {first}, middle or {last}.");
    }

    /// <summary>
    /// The anchor a line at <paramref name="at"/> is kept from (decision 1252) and its offset from it: the edit's own when the user
    /// chose one; else the edge nearer and the distance from it, which is what the line keeps now.
    /// </summary>
    public static (string Anchor, double Offset, bool Chosen) AnchorAt(CurtainGridEdits e, string dir, double at, double extent)
    {
        var mine = e.Of(dir).FirstOrDefault(x => x.Anchor != null && x.Op != "remove" && Math.Abs(x.PositionIn(dir, extent) - at) < 1e-6);
        if (mine != null) return (mine.Anchor!, mine.At, true);
        var (first, last) = CurtainGridEdits.Edges(dir);
        var from = at <= extent / 2 ? first : last;
        return (from, GridLineEdit.Measured(dir, from, at, extent), false);
    }

    /// <summary>Whether a label names a further division's line or a division's end (decision 1253: <c>b.2</c>, <c>b.s</c>, <c>s</c>, <c>e</c>), not the first division's (a number) or an added line's.</summary>
    static bool IsDivisionLine(string label) => label is "s" or "e" || CurtainGrid.DivisionOf(label) != null;

    static CommandException Locked() => new("The curtain wall's grid is locked: unlock the wall, or that line, member or cell, first.");

    static string Dir(JsonObject a) => (string?)a["dir"] is "u" or "v" ? (string)a["dir"]! : throw new CommandException("Which way: u (a line along the wall, a mullion) or v (a line up it, a transom)?");

    static List<string> Keys(JsonObject a)
    {
        var keys = (a["keys"] as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
        if (keys.Count == 0) throw new CommandException("Which cells?");
        return keys;
    }

    /// <summary>The wall, its edits, the direction and the label of the line a command names; an edge refused.</summary>
    static (Entity W, CurtainGridEdits E, string Dir, string Label) Line(ICommandContext ctx, JsonObject a)
    {
        var w = Spatial.Require(ctx.Model, (string?)a["id"], CurtainWalls.Class);
        var dir = Dir(a);
        var label = (string?)a["line"] ?? Json.Number(a["line"])?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? throw new CommandException("Which line? Give its label (3, a1).");
        var (_, _, l) = CurtainWalls.LayoutOf(ctx.Model, w);
        var labels = Labels(l, dir);
        var k = labels.IndexOf(label);
        if (k < 0) throw new CommandException($"The curtain wall has no line {dir}:{label}.");
        if (k == 0 || k == labels.Count - 1) throw new CommandException("An edge of the curtain wall is moved with the wall itself (its ends, its height, its boundary).");
        if ((dir == "u" ? l.UKind(k) : l.VKind(k)) == "bend") throw new CommandException("That line is where the boundary bends: it follows the boundary.");
        return (w, CurtainGridEdits.Of(w), dir, label);
    }

    /// <summary>
    /// The place of a line among the lines the rule lays (1 … n) and n. Along a wall under a boundary the labels are places among all
    /// the lines (the bends' too): there the line is found among the rule's by where it stands; a bend line is refused.
    /// </summary>
    static (int Index, int N) RuleIndex(IModelView m, Entity w, CurtainLayout l, string dir, string label)
    {
        var spec = CurtainWalls.SpecOf(m, w);
        var grid = dir == "u" ? spec.U : spec.V;
        var rule = grid.Lines(Extent(l, dir));
        if (dir == "u" && CurtainWalls.ProfileOf(m, w) != null)
        {
            var e = CurtainGridEdits.Of(w);
            var axis = GridAxis.Resolve("u", grid, Extent(l, dir), e.U, spec.Mullion.Width * 1.01, adds: false);
            var at = l.U[Labels(l, dir).IndexOf(label)];
            var k = Enumerable.Range(0, axis.At.Count).FirstOrDefault(i => Math.Abs(axis.At[i] - at) < 1e-9, -1);
            if (k <= 0 || k == axis.At.Count - 1) throw new CommandException("That line is where the boundary bends: it follows the boundary.");
            return int.TryParse(axis.Labels[k], out var at0) ? (at0, rule.Count) : throw new CommandException($"The curtain wall has no line {dir}:{label}.");
        }
        if (!int.TryParse(label, out var index)) throw new CommandException($"The curtain wall has no line {dir}:{label}.");
        return (index, rule.Count);
    }
}
