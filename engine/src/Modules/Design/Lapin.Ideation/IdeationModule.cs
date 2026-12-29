using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// The ideation board, an open module (PR #278 rebuilt, docs/user/ideation.md): rooms sketched as polygons, sticky notes,
/// decision cards and logic nodes, connectors between them, on a board of its own; read as a cell complex
/// (<see cref="CellComplex"/>), summed up for the assistant and MCP (<see cref="IdeationContext"/>), and sent to the architecture
/// module's Shell as its body and rooms (<see cref="IdeationShell"/>). Each command is one undo step. The log of authors and
/// decisions (<see cref="IdeationLog"/>) is off by default.
/// </summary>
public sealed class IdeationModule : ILapinModule
{
    public string Id => "ideation";
    public string Name => "Ideation board";

    public void Register(IModuleRegistry r)
    {
        r.Class(new(Ideations.Class, "Ideation board", [], "#8b7cf6", Kind: "resource", Template: false));
        r.Class(new(Ideations.CellClass, "Ideation cell", [], "#d8e9ff", Kind: "resource", Template: false));
        r.Class(new(Ideations.NoteClass, "Ideation note", [], "#fef9c3", Kind: "resource", Template: false));
        r.Class(new(Ideations.LinkClass, "Ideation connector", [], "#94a3b8", Kind: "resource", Template: false));
        // element.delete on a board takes what is on it; on a cell or a note, its connectors.
        r.Service<IDeletionFollowers>(new Followers());

        // ─── Queries ─────────────────────────────────────────────────────

        // The project's boards: {ideations: [{id, name, storeyId, log, cells, notes, shellId}]}.
        r.Query("list", (q, _) => new JsonObject
        {
            ["ideations"] = new JsonArray([.. q.Model.OfClass(Ideations.Class).OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).Select(b => (JsonNode)new JsonObject
            {
                ["id"] = b.Id, ["name"] = b.Name, ["storeyId"] = b.Str("storeyId"), ["log"] = IdeationLog.On(b),
                ["cells"] = Ideations.Items(q.Model, b.Id, Ideations.CellClass).Count(),
                ["notes"] = Ideations.Items(q.Model, b.Id, Ideations.NoteClass).Count(),
                ["shellId"] = b.Str("shellId") is { } s && q.Model.Get(s) != null ? s : null,
            })]),
        });

        // A board as the interface draws it ({id}): its cells (with area and centroid), notes, connectors and its cell complex.
        r.Query("read", (q, a) => Ideations.Read(q.Model, Ideations.Board(q.Model, (string?)a["id"])));

        // The cell complex alone ({id}): outline, partitions, adjacencies (T-junctions split, 1 mm), overlaps, rooms. Read only:
        // ideation.buildShell is what makes the shell.
        // catalogue description: A cell complex checked before ideation.buildShell: {id} → its outline, partitions, adjacencies, overlaps and rooms. Nothing changes.
        r.Query("analyze", (q, a) =>
        {
            var board = Ideations.Board(q.Model, (string?)a["id"]);
            var levels = IdeationLevels.Of(q.Model, board);
            var all = IdeationLevels.ComplexJson(levels, IdeationLevels.Complexes(q.Model, board, levels));
            all["levels"] = IdeationLevels.ToJson(q.Model, board, levels, IdeationLevels.Complexes(q.Model, board, levels));
            return all;
        });

        // For the assistant and MCP ({id, includeLog?: true}): the board as data and Markdown.
        r.Query("context", (q, a) => IdeationContext.Of(q.Model, Ideations.Board(q.Model, (string?)a["id"]), Ideations.Bool(a["includeLog"], true)));

        // The board's log ({id, itemId?, author?, onlyDecisions?}): {log, entries}; empty while the log is off and nothing was kept.
        r.Query("log", (q, a) =>
        {
            var board = Ideations.Board(q.Model, (string?)a["id"]);
            var item = (string?)a["itemId"];
            var author = (string?)a["author"];
            var decisions = Ideations.Bool(a["onlyDecisions"], false);
            var entries = IdeationLog.Entries(board).OfType<JsonObject>()
                .Where(e => item is not { Length: > 0 } || (string?)e["itemId"] == item)
                .Where(e => author is not { Length: > 0 } || string.Equals((string?)e["author"], author, StringComparison.OrdinalIgnoreCase))
                .Where(e => !decisions || (string?)e["decision"] is { Length: > 0 });
            return new JsonObject { ["log"] = IdeationLog.On(board), ["limit"] = IdeationLog.Limit(board), ["entries"] = new JsonArray([.. entries.Select(e => e.DeepClone())]) };
        });

        // ─── The board ───────────────────────────────────────────────────

        // A new board ({name?, storeyId?, log?: false}): {id, name}.
        r.Command("create", "New ideation board", (ctx, a) =>
        {
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Ideation board {ctx.Model.OfClass(Ideations.Class).Count() + 1}";
            var attrs = new JsonObject { ["log"] = Ideations.Bool(a["log"], false) };
            if ((string?)a["storeyId"] is { Length: > 0 } sid)
                attrs["storeyId"] = ctx.Model.Get(sid) is { Class: IfcClass.BuildingStorey } ? sid : throw new CommandException("There is no such storey.");
            var e = new Entity(ctx.NewId(), Ideations.Class, name, attrs);
            IdeationLog.Add(ctx, e, attrs, "create", null, (string?)a["decision"], $"Created the board {name}");
            ctx.Add(e.With(attrs: attrs));
            return new JsonObject { ["id"] = e.Id, ["name"] = name };
        });

        // A board renamed or moved to another storey ({id, name?, storeyId?}).
        r.Command("update", "Edit ideation board", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            var attrs = board.CloneAttrs();
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : board.Name;
            if (a.ContainsKey("storeyId"))
            {
                // With levels, the board's own storey's level moves to the storey given (its rooms with it).
                var levels = IdeationLevels.Of(ctx.Model, board);
                var was = IdeationLevels.Primary(ctx.Model, board);
                if ((string?)a["storeyId"] is { Length: > 0 } sid)
                {
                    if (ctx.Model.Get(sid) is not { Class: IfcClass.BuildingStorey }) throw new CommandException("There is no such storey.");
                    if (sid != was && levels.Any(l => l.Id == sid)) throw new CommandException("That storey is another level of the board.");
                    attrs["storeyId"] = sid;
                    if (board.Attrs["levels"] is JsonArray)
                        IdeationLevels.Write(attrs, levels.Select(l => l.Id == was ? l with { Storey = ctx.Model.Get(sid)! } : l with { SameAs = l.SameAs == was ? sid : l.SameAs }), sid);
                }
                else if (board.Attrs["levels"] is not JsonArray) attrs.Remove("storeyId");
            }
            IdeationLog.Add(ctx, board, attrs, "update", null, (string?)a["decision"], name != board.Name ? $"Renamed {board.Name} → {name}" : "Changed the board");
            ctx.Replace(board.With(name: name, attrs: attrs));
            return null;
        });

        // The log turned on or off ({id, on, limit?}): an opt-in per board, since it keeps names and times in the file.
        r.Command("setLog", "Ideation board log", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            var on = a["on"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : throw new CommandException("Say on: true or false.");
            var attrs = board.CloneAttrs();
            attrs["log"] = on;
            if (Json.Number(a["limit"]) is { } limit)
                attrs["logLimit"] = limit >= 1 && limit <= IdeationLog.MaxLimit ? (int)limit : throw new CommandException($"A log keeps 1 to {IdeationLog.MaxLimit} entries.");
            if (IdeationLog.Limit(board.With(attrs: attrs)) is var l && attrs["logEntries"] is JsonArray entries && entries.Count > l)
                attrs["logEntries"] = new JsonArray([.. entries.Skip(entries.Count - l).Select(x => x?.DeepClone())]);
            IdeationLog.Add(ctx, board, attrs, "setLog", null, (string?)a["decision"], "Log turned on");
            ctx.Replace(board.With(attrs: attrs));
            return new JsonObject { ["log"] = on };
        });

        // The log pruned ({id, keep?: 0}): the newest `keep` entries stay.
        r.Command("clearLog", "Clear ideation board log", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            var keep = Math.Max(0, (int)(Json.Number(a["keep"]) ?? 0));
            var entries = IdeationLog.Entries(board);
            var attrs = board.CloneAttrs();
            if (keep == 0) attrs.Remove("logEntries");
            else attrs["logEntries"] = new JsonArray([.. entries.Skip(Math.Max(0, entries.Count - keep)).Select(x => x?.DeepClone())]);
            ctx.Replace(board.With(attrs: attrs));
            return new JsonObject { ["removed"] = Math.Max(0, entries.Count - keep) };
        });

        // A board and everything on it deleted ({id}). The shell it built stays: it is the model's now.
        r.Command("delete", "Delete ideation board", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            foreach (var item in Ideations.AllItems(ctx.Model, board.Id).ToList()) ctx.Remove(item.Id);
            ctx.Remove(board.Id);
            return null;
        });

        // Build shell ({id}): the cells as the Shell's body and rooms, built, one undo step (IdeationShell).
        r.Command("buildShell", "Build shell from ideation board", (ctx, a) => IdeationShell.Build(ctx, Ideations.Board(ctx.Model, (string?)a["id"])));

        // ─── Levels (decisions 4410–4419; IdeationLevels), each one undo step ───

        // A level added ({id, storeyId? | name?, elevation?, height?, sameAs?, copyFrom?}): an existing storey, else a new one (the
        // project's storey.create: above the highest unless an elevation is given); sameAs links it to a level (a typical floor),
        // copyFrom duplicates a level's rooms onto it. {storeyId, copied}.
        r.Command("addLevel", "Add ideation board level", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            var levels = IdeationLevels.Of(ctx.Model, board);
            var primary = IdeationLevels.Primary(ctx.Model, board);
            string storeyId;
            if ((string?)a["storeyId"] is { Length: > 0 } given)
            {
                if (ctx.Model.Get(given) is not { Class: IfcClass.BuildingStorey }) throw new CommandException("There is no such storey.");
                if (levels.Any(l => l.Id == given)) throw new CommandException("That storey is a level of the board already.");
                storeyId = given;
            }
            else
            {
                var make = (ctx.Services as ModuleCatalog)?.Command("storey.create") ?? throw new CommandException("Storeys are not made here.");
                var args = new JsonObject();
                foreach (var k in new[] { "name", "elevation", "height" }) if (a[k] is { } v) args[k] = v.DeepClone();
                storeyId = (string?)make.Handler(ctx, args)?["id"] ?? throw new CommandException("The storey was not made.");
            }
            var sameAs = (string?)a["sameAs"] is { Length: > 0 } sa ? IdeationLevels.Find(levels, sa).Id : null;
            var copyFrom = (string?)a["copyFrom"] is { Length: > 0 } cf ? IdeationLevels.Source(levels, IdeationLevels.Find(levels, cf).Id) : null;
            if (sameAs != null && copyFrom != null) throw new CommandException("A level is the same as another, or a copy of one: not both.");
            var st = ctx.Model.Get(storeyId)!;
            var next = levels.Append(new IdeationLevels.Level(st, sameAs)).ToList();
            var b = ctx.Model.Get(board.Id)!;
            var attrs = b.CloneAttrs();
            IdeationLevels.Write(attrs, next, primary);
            ctx.Replace(b.With(attrs: attrs));
            var copied = copyFrom != null ? IdeationLevels.CopyRooms(ctx, b, copyFrom, storeyId) : [];
            IdeationLog.Write(ctx, ctx.Model.Get(board.Id)!, "addLevel", null, (string?)a["decision"], sameAs != null ? $"Added {st.Name}, the same as {ctx.Model.Get(sameAs)?.Name}" : copyFrom != null ? $"Added {st.Name}, a copy of {ctx.Model.Get(copyFrom)?.Name}" : $"Added {st.Name}");
            return new JsonObject { ["storeyId"] = storeyId, ["copied"] = copied.Count };
        });

        // A level linked to another ({id, storeyId, sameAs}: its rooms become that level's, a typical floor), or made independent
        // ({id, storeyId, sameAs: null}: the rooms it shows copied onto it). A level with rooms of its own is not linked.
        r.Command("setLevel", "Link ideation board level", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            var levels = IdeationLevels.Of(ctx.Model, board);
            var level = IdeationLevels.Find(levels, (string?)a["storeyId"]);
            var primary = IdeationLevels.Primary(ctx.Model, board);
            var to = (string?)a["sameAs"] is { Length: > 0 } sa ? IdeationLevels.Find(levels, sa).Id : null;
            if (to == level.SameAs) return new JsonObject { ["copied"] = 0 };
            if (to != null)
            {
                if (IdeationLevels.Source(levels, to) == level.Id) throw new CommandException($"{ctx.Model.Get(to)?.Name} follows {level.Storey.Name}: a level cannot follow itself.");
                if (IdeationLevels.OwnCells(ctx.Model, board, level.Id).Any()) throw new CommandException($"{level.Storey.Name} has rooms of its own: remove them, or remove the level and add it as the same as another.");
            }
            var copyFrom = to == null ? IdeationLevels.Source(levels, level.Id) : null;
            var next = levels.Select(l => l.Id == level.Id ? l with { SameAs = to } : l).ToList();
            var attrs = board.CloneAttrs();
            IdeationLevels.Write(attrs, next, primary);
            ctx.Replace(board.With(attrs: attrs));
            var copied = copyFrom != null ? IdeationLevels.CopyRooms(ctx, ctx.Model.Get(board.Id)!, copyFrom, level.Id) : [];
            IdeationLog.Write(ctx, ctx.Model.Get(board.Id)!, "setLevel", null, (string?)a["decision"], to != null ? $"{level.Storey.Name} is the same as {ctx.Model.Get(to)?.Name}" : $"{level.Storey.Name} made independent");
            return new JsonObject { ["copied"] = copied.Count };
        });

        // A level taken off the board ({id, storeyId}) with its rooms and notes; the storey stays in the project. The board's own
        // storey's level goes only when another is left (that one becomes the board's), and a level another follows is not removed.
        r.Command("removeLevel", "Remove ideation board level", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["id"]);
            var levels = IdeationLevels.Of(ctx.Model, board);
            var level = IdeationLevels.Find(levels, (string?)a["storeyId"]);
            if (levels.Count == 1) throw new CommandException("A board keeps one level at least.");
            if (levels.FirstOrDefault(l => l.SameAs == level.Id) is { } follower)
                throw new CommandException($"{follower.Storey.Name} is the same as {level.Storey.Name}: make it independent first.");
            var primary = IdeationLevels.Primary(ctx.Model, board);
            var items = IdeationLevels.OwnCells(ctx.Model, board, level.Id)
                .Concat(Ideations.Items(ctx.Model, board.Id, Ideations.NoteClass).Where(n => IdeationLevels.LevelOf(n, primary) == level.Id)).ToList();
            var next = levels.Where(l => l.Id != level.Id).ToList();
            var newPrimary = level.Id == primary ? next[0].Id : primary;
            // The items that named no level were on the board's own storey: named so now, before it moves.
            if (newPrimary != primary)
                foreach (var e in Ideations.Items(ctx.Model, board.Id, Ideations.CellClass).Concat(Ideations.Items(ctx.Model, board.Id, Ideations.NoteClass)).ToList())
                    if (e.Str("storeyId") == null && !items.Contains(e)) { var at = e.CloneAttrs(); at["storeyId"] = primary; ctx.Replace(e.With(attrs: at)); }
            if (items.Count > 0) Remove(ctx, items, (string?)a["reason"]);
            var attrs = ctx.Model.Get(board.Id)!.CloneAttrs();
            IdeationLevels.Write(attrs, next, newPrimary);
            ctx.Replace(ctx.Model.Get(board.Id)!.With(attrs: attrs));
            return new JsonObject { ["removed"] = items.Count };
        });

        // ─── Cells ───────────────────────────────────────────────────────

        // A cell ({ideationId, polygon: [[x, y], …] | rect: [x, y, width, depth], arcs?, name?, function?, color?, roomConfig?,
        // decision?}): {id, key, area}. arcs: a rise per side (ArcOutline's), the outline kept anticlockwise.
        r.Command("addCell", "Add ideation cell", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["ideationId"]);
            var shape = Ideations.ParseShape(a);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Room {Ideations.Items(ctx.Model, board.Id, Ideations.CellClass).Count() + 1}";
            var function = ((string?)a["function"])?.Trim() is { Length: > 0 } f ? f : "Room";
            var key = Ideations.NextKey(ctx.Model, board.Id);
            var level = LevelArg(ctx.Model, board, a);
            var attrs = new JsonObject
            {
                [Ideations.BoardKey] = board.Id, ["key"] = key, ["function"] = function,
                ["color"] = (string?)a["color"] ?? "#d8e9ff", ["status"] = "draft",
                ["roomConfig"] = a["roomConfig"] is JsonObject rc ? rc.DeepClone() : new JsonObject(),
            };
            Ideations.Write(attrs, shape);
            if (level != null) attrs["storeyId"] = level;
            var e = new Entity(ctx.NewId(), Ideations.CellClass, name, attrs);
            ctx.Add(e);
            var area = shape.Area;
            IdeationLog.Write(ctx, board, "addCell", e, (string?)a["decision"], $"Added {name} ({function}, {area:0.##} m²)");
            return new JsonObject { ["id"] = e.Id, ["key"] = key, ["area"] = Math.Round(area, 3) };
        });

        // A cell changed ({id, name?, function?, polygon? | rect?, arcs?, status?, color?, roomConfig?, decision?}); arcs alone bends
        // the sides of the outline it has.
        r.Command("updateCell", "Edit ideation cell", (ctx, a) =>
        {
            var cell = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Ideations.CellClass } c ? c : throw new CommandException("There is no such cell.");
            var attrs = cell.CloneAttrs();
            var changes = new JsonObject();
            var name = cell.Name;
            if (((string?)a["name"])?.Trim() is { Length: > 0 } nn && nn != cell.Name) { changes["name"] = new JsonObject { ["from"] = cell.Name, ["to"] = nn }; name = nn; }
            if (((string?)a["function"])?.Trim() is { Length: > 0 } fn && fn != cell.Str("function")) { changes["function"] = new JsonObject { ["from"] = cell.Str("function"), ["to"] = fn }; attrs["function"] = fn; }
            if (a["polygon"] != null || a["rect"] != null || a["arcs"] != null)
            {
                var was = Ideations.Shape(cell);
                var given = a["polygon"] != null || a["rect"] != null ? a : new JsonObject { ["polygon"] = Ideations.PolyJson(was.Corners), ["arcs"] = a["arcs"]?.DeepClone() };
                var shape = Ideations.ParseShape(given, ArcOutline.Rises(cell.Attrs[ArcOutline.Key], Ideations.Polygon(cell).Count));
                changes["area"] = new JsonObject { ["from"] = Math.Round(was.Area, 3), ["to"] = Math.Round(shape.Area, 3) };
                Ideations.Write(attrs, shape);
            }
            if ((string?)a["status"] is { Length: > 0 } st)
            {
                if (!Ideations.Statuses.Contains(st)) throw new CommandException($"A cell's status is one of {string.Join(", ", Ideations.Statuses)}.");
                if (st != cell.Str("status")) changes["status"] = new JsonObject { ["from"] = cell.Str("status"), ["to"] = st };
                attrs["status"] = st;
            }
            if ((string?)a["color"] is { Length: > 0 } col) attrs["color"] = col;
            if (a["roomConfig"] is JsonObject rc) { attrs["roomConfig"] = rc.DeepClone(); changes["roomConfig"] = true; }
            var next = cell.With(name: name, attrs: attrs);
            ctx.Replace(next);
            if (cell.Str(Ideations.BoardKey) is { } bid && ctx.Model.Get(bid) is { Class: Ideations.Class } board)
                IdeationLog.Write(ctx, board, "updateCell", next, (string?)a["decision"], $"Changed {name}", changes);
            return null;
        });

        // ─── A cell's outline edited (decisions 4390–4399; CellShapes), each one undo step: {polygon, arcs, area} ───

        // A side pushed outwards (pulled in: negative) along its normal ({id, edge, by, from?, to?}): with from and to (m along the
        // side from its start) only that part moves, making an L (a part up to a corner), a notch or a bump.
        r.Command("pushEdge", "Push a room's side", (ctx, a) => EditShape(ctx, a, "pushEdge", o =>
            CellShapes.Push(o, Index(a, "edge"), Json.Number(a["by"]) ?? throw new CommandException("How far: by, in metres (outwards positive)."), Json.Number(a["from"]), Json.Number(a["to"])),
            o => $"Pushed side {Index(a, "edge")} by {Json.Number(a["by"]):0.###} m"));

        // A side split ({id, edge, at}: m from its start): a corner on it, so a part of it can be pushed.
        r.Command("splitEdge", "Split a room's side", (ctx, a) => EditShape(ctx, a, "splitEdge", o =>
            CellShapes.Split(o, Index(a, "edge"), Json.Number(a["at"]) ?? throw new CommandException("Where: at, in metres from the side's start.")),
            _ => $"Split side {Index(a, "edge")}"));

        // A corner moved ({id, corner, to: [x, y] | by: [dx, dy], free?}): a square corner stays square unless free.
        r.Command("moveCorner", "Move a room's corner", (ctx, a) => EditShape(ctx, a, "moveCorner", o =>
        {
            var k = Index(a, "corner");
            if (k < 0 || k >= o.Count) throw new CommandException($"The room has corners 0 to {o.Count - 1}.");
            var to = Args.TryPoint(a["to"]) ?? (Args.TryPoint(a["by"]) is { } by ? o.Corners[k] + by : throw new CommandException("Where: to: [x, y] or by: [dx, dy], in metres."));
            return CellShapes.MoveCorner(o, k, to, Ideations.Bool(a["free"], false));
        }, _ => $"Moved corner {Index(a, "corner")}"));

        // A side made an arc ({id, edge, sagitta}: its bulge outwards in metres, inwards negative, 0 straight; a half circle at most).
        r.Command("setArc", "Make a room's side an arc", (ctx, a) => EditShape(ctx, a, "setArc", o =>
            CellShapes.SetArc(o, Index(a, "edge"), Json.Number(a["sagitta"]) ?? throw new CommandException("How much: sagitta, in metres (0: straight).")),
            _ => Json.Number(a["sagitta"]) is 0d ? $"Made side {Index(a, "edge")} straight" : $"Made side {Index(a, "edge")} an arc"));

        // A corner removed ({id, corner}): its two sides become one straight side.
        r.Command("removeCorner", "Remove a room's corner", (ctx, a) => EditShape(ctx, a, "removeCorner", o => CellShapes.RemoveCorner(o, Index(a, "corner")),
            _ => $"Removed corner {Index(a, "corner")}"));

        // A side given its length ({id, edge, length}, m): its end moves along it, the side after it pushed (a temporary dimension typed).
        r.Command("setSideLength", "Set a room's side length", (ctx, a) => EditShape(ctx, a, "setSideLength", o =>
            CellShapes.SetLength(o, Index(a, "edge"), Json.Number(a["length"]) ?? throw new CommandException("How long: length, in metres.")),
            _ => $"Side {Index(a, "edge")} made {Json.Number(a["length"]):0.###} m"));

        // ─── Notes ───────────────────────────────────────────────────────

        // A note, decision card or logic node ({ideationId, kind?, title?, text?, at?: [x, y], color?, status?, tags?, linkedCellIds?}).
        r.Command("addNote", "Add ideation note", (ctx, a) =>
        {
            var board = Ideations.Board(ctx.Model, (string?)a["ideationId"]);
            var kind = (string?)a["kind"] ?? "note";
            if (!Ideations.NoteKinds.Contains(kind)) throw new CommandException($"A note is one of {string.Join(", ", Ideations.NoteKinds)}.");
            var title = ((string?)a["title"])?.Trim() is { Length: > 0 } t ? t : kind == "decision" ? "Decision" : kind == "logicNode" ? "Step" : "Note";
            var at = Args.TryPoint(a["at"]) ?? new Vec2(Json.Number(a["x"]) ?? 0, Json.Number(a["y"]) ?? 0);
            var attrs = new JsonObject
            {
                [Ideations.BoardKey] = board.Id, ["kind"] = kind, ["text"] = (string?)a["text"] ?? "", ["at"] = Ideations.Pt(at),
                ["color"] = (string?)a["color"] ?? (kind == "decision" ? "#fde68a" : kind == "logicNode" ? "#e0e7ff" : "#fef9c3"),
                ["status"] = (string?)a["status"] ?? "open",
                ["tags"] = a["tags"] is JsonArray tg ? tg.DeepClone() : new JsonArray(),
                ["linkedCellIds"] = a["linkedCellIds"] is JsonArray lc ? new JsonArray([.. lc.Select(x => (string?)x).Where(x => ctx.Model.Get(x ?? "") is { Class: Ideations.CellClass } c && c.Str(Ideations.BoardKey) == board.Id).Select(x => (JsonNode)x!)]) : new JsonArray(),
            };
            if (LevelArg(ctx.Model, board, a) is { } nl) attrs["storeyId"] = nl;
            var e = new Entity(ctx.NewId(), Ideations.NoteClass, title, attrs);
            ctx.Add(e);
            IdeationLog.Write(ctx, board, "addNote", e, (string?)a["decision"], $"Added a {kind}: {title}");
            return new JsonObject { ["id"] = e.Id, ["kind"] = kind };
        });

        // A note changed ({id, title?, text?, kind?, status?, color?, at?}).
        r.Command("updateNote", "Edit ideation note", (ctx, a) =>
        {
            var note = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Ideations.NoteClass } n ? n : throw new CommandException("There is no such note.");
            var attrs = note.CloneAttrs();
            var title = ((string?)a["title"])?.Trim() is { Length: > 0 } t ? t : note.Name;
            if (a["text"] is JsonValue tv && tv.TryGetValue<string>(out var text)) attrs["text"] = text;
            if ((string?)a["kind"] is { Length: > 0 } kind) attrs["kind"] = Ideations.NoteKinds.Contains(kind) ? kind : throw new CommandException($"A note is one of {string.Join(", ", Ideations.NoteKinds)}.");
            if ((string?)a["status"] is { Length: > 0 } st) attrs["status"] = st;
            if ((string?)a["color"] is { Length: > 0 } col) attrs["color"] = col;
            if (Args.TryPoint(a["at"]) is { } at) attrs["at"] = Ideations.Pt(at);
            var next = note.With(name: title, attrs: attrs);
            ctx.Replace(next);
            if (note.Str(Ideations.BoardKey) is { } bid && ctx.Model.Get(bid) is { Class: Ideations.Class } board)
                IdeationLog.Write(ctx, board, "updateNote", next, (string?)a["decision"], $"Changed {title}");
            return null;
        });

        // Cells and notes moved together ({ids, by: [dx, dy]}).
        r.Command("move", "Move on ideation board", (ctx, a) =>
        {
            var by = Args.TryPoint(a["by"]) ?? throw new CommandException("How far: by: [dx, dy], in metres.");
            foreach (var id in Args.Ids(a))
            {
                if (ctx.Model.Get(id) is not { } e) continue;
                var attrs = e.CloneAttrs();
                if (e.Class == Ideations.CellClass) attrs["polygon"] = Ideations.PolyJson(Ideations.Polygon(e).Select(p => p + by));
                else if (e.Class == Ideations.NoteClass) attrs["at"] = Ideations.Pt((Args.TryPoint(e.Attrs["at"]) ?? new Vec2(0, 0)) + by);
                else continue;
                ctx.Replace(e.With(attrs: attrs));
                if (e.Str(Ideations.BoardKey) is { } bid && ctx.Model.Get(bid) is { Class: Ideations.Class } board)
                    IdeationLog.Write(ctx, board, "move", e, null, $"Moved {e.Name} by {by.X:0.###}, {by.Y:0.###} m");
            }
            return null;
        });

        // ─── Connectors ──────────────────────────────────────────────────

        // Two cells or notes of the same board connected ({fromId, toId, ideationId?, kind?: flow, label?, directed?: true}).
        r.Command("connect", "Connect on ideation board", (ctx, a) =>
        {
            var from = ctx.Model.Get((string?)a["fromId"] ?? "");
            var to = ctx.Model.Get((string?)a["toId"] ?? "");
            if (from is not { Class: Ideations.CellClass or Ideations.NoteClass } || to is not { Class: Ideations.CellClass or Ideations.NoteClass })
                throw new CommandException("A connector joins two cells or notes of a board.");
            if (from.Id == to.Id) throw new CommandException("A connector joins two different items.");
            var boardId = from.Str(Ideations.BoardKey);
            if (boardId == null || to.Str(Ideations.BoardKey) != boardId) throw new CommandException("A connector joins two items of the same board.");
            if ((string?)a["ideationId"] is { Length: > 0 } given && given != boardId) throw new CommandException("Those items are on another board.");
            var board = Ideations.Board(ctx.Model, boardId);
            var kind = (string?)a["kind"] ?? "flow";
            if (!Ideations.LinkKinds.Contains(kind)) throw new CommandException($"A connector is one of {string.Join(", ", Ideations.LinkKinds)}.");
            var label = (string?)a["label"] ?? "";
            var attrs = new JsonObject
            {
                [Ideations.BoardKey] = boardId, ["fromId"] = from.Id, ["toId"] = to.Id, ["kind"] = kind, ["label"] = label, ["directed"] = Ideations.Bool(a["directed"], true),
            };
            var e = new Entity(ctx.NewId(), Ideations.LinkClass, label.Length > 0 ? label : $"{from.Name} → {to.Name}", attrs);
            ctx.Add(e);
            IdeationLog.Write(ctx, board, "connect", e, (string?)a["decision"], $"Connected {from.Name} → {to.Name} ({kind})");
            return new JsonObject { ["id"] = e.Id };
        });

        // Cells, notes or connectors taken off their board ({id | ids, reason?}), with the connectors that end on them.
        r.Command("removeItem", "Remove from ideation board", (ctx, a) =>
        {
            var items = Args.Ids(a).Select(id => ctx.Model.Get(id)).OfType<Entity>().ToList();
            if (items.Count == 0 || items.Any(e => !Ideations.IsItem(e))) throw new CommandException("That is no cell, note or connector of a board.");
            var removed = Remove(ctx, items, (string?)a["reason"]);
            return new JsonObject { ["removed"] = new JsonArray([.. removed.Select(x => (JsonNode)x)]) };
        });
    }

    /// <summary>
    /// The level a new room or note goes on ({storeyId?}: a level of the board; a linked one's rooms are its source's, so a room
    /// drawn there goes to the source); null for the board's own storey (kept without a level, as before levels).
    /// </summary>
    static string? LevelArg(IModelView m, Entity board, JsonObject a)
    {
        if ((string?)a["storeyId"] is not { Length: > 0 } sid) return null;
        var levels = IdeationLevels.Of(m, board);
        var at = IdeationLevels.Source(levels, IdeationLevels.Find(levels, sid).Id);
        return at == IdeationLevels.Primary(m, board) ? null : at;
    }

    static int Index(JsonObject a, string key) =>
        Json.Number(a[key]) is { } v && v == Math.Floor(v) && v >= 0 ? (int)v : throw new CommandException($"Which one: {key}, a number from 0.");

    /// <summary>A cell's outline changed by <paramref name="edit"/>, written back anticlockwise, logged: {polygon, arcs, area}.</summary>
    static JsonObject EditShape(ICommandContext ctx, JsonObject a, string action, Func<CellShapes.Outline, CellShapes.Outline> edit, Func<CellShapes.Outline, string> summary)
    {
        var cell = ctx.Model.Get((string?)a["id"] ?? "") is { Class: Ideations.CellClass } c ? c : throw new CommandException("There is no such cell.");
        var was = Ideations.Shape(cell);
        var now = edit(was);
        var attrs = cell.CloneAttrs();
        Ideations.Write(attrs, now);
        var next = cell.With(attrs: attrs);
        ctx.Replace(next);
        if (cell.Str(Ideations.BoardKey) is { } bid && ctx.Model.Get(bid) is { Class: Ideations.Class } board)
            IdeationLog.Write(ctx, board, action, next, (string?)a["decision"], $"{cell.Name}: {summary(now)}",
                new JsonObject { ["area"] = new JsonObject { ["from"] = Math.Round(was.Area, 3), ["to"] = Math.Round(now.Area, 3) } });
        return new JsonObject
        {
            ["polygon"] = Ideations.PolyJson(now.Corners), ["arcs"] = new JsonArray([.. now.Rises.Select(r => (JsonNode)Math.Round(r, 6))]),
            ["area"] = Math.Round(now.Area, 4),
        };
    }

    /// <summary>Items removed with the connectors ending on them, a log entry each on its board (when the log is on).</summary>
    static List<string> Remove(ICommandContext ctx, IReadOnlyList<Entity> items, string? reason, IReadOnlySet<string>? alsoGoing = null)
    {
        var ids = items.Select(e => e.Id).ToHashSet();
        var all = items.Concat(Ideations.LinksOf(ctx.Model, ids).Where(l => !ids.Contains(l.Id))).Where(e => alsoGoing == null || !alsoGoing.Contains(e.Id) || ids.Contains(e.Id)).ToList();
        var removed = new List<string>();
        foreach (var e in all)
        {
            if (ctx.Model.Get(e.Id) == null) continue;
            if (alsoGoing == null || !alsoGoing.Contains(e.Id)) ctx.Remove(e.Id);
            removed.Add(e.Id);
            if (e.Str(Ideations.BoardKey) is { } bid && ctx.Model.Get(bid) is { Class: Ideations.Class } board && alsoGoing?.Contains(bid) != true)
                IdeationLog.Write(ctx, board, "removeItem", e, reason, $"Removed {e.Name}");
        }
        return removed;
    }

    /// <summary>What element.delete takes with a board (everything on it) or a cell or note (its connectors).</summary>
    sealed class Followers : IDeletionFollowers
    {
        public void Deleting(ICommandContext ctx, IReadOnlySet<string> deleting)
        {
            var boards = deleting.Select(id => ctx.Model.Get(id)).OfType<Entity>().Where(e => e.Class == Ideations.Class).ToList();
            foreach (var b in boards)
                foreach (var item in Ideations.AllItems(ctx.Model, b.Id).ToList())
                    if (!deleting.Contains(item.Id)) ctx.Remove(item.Id);
            var items = deleting.Select(id => ctx.Model.Get(id)).OfType<Entity>().Where(e => e.Class is Ideations.CellClass or Ideations.NoteClass or Ideations.LinkClass).ToList();
            if (items.Count == 0) return;
            // The items element.delete itself removes are logged here (they are still there), their connectors removed with them.
            Remove(ctx, items, null, deleting);
        }
    }
}
