using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Miro-like Ideation Canvas → Cell Complex → Shell extension (Section D, Ionuț's proposal):
/// loose polygonal cells (configurable like Rooms: function, doors, windows, interior finishes) that form a touching
/// cell complex driving a Shell silhouette, combined with sticky notes, logic/flow diagrams, a toggleable per-element
/// Author &amp; Decision Audit Log for coordination &amp; project management, and full structured + Markdown context export
/// for both in-app AI Assistants and Lapin MCP.
/// </summary>
public static class IdeationBoard
{
    public const string BoardClass = "LapinBoard";
    public const string CellClass = "LapinBoardCell";
    public const string NoteClass = "LapinBoardNote";
    public const string EdgeClass = "LapinBoardEdge";

    static readonly string[] ValidStatuses = ["draft", "proposed", "approved", "locked"];
    static readonly string[] ValidNoteKinds = ["note", "decision", "logicNode"];
    static readonly string[] ValidEdgeKinds = ["adjacency", "flow", "dependency", "decision"];

    public static bool TracksAuthors(Entity board) =>
        board.Attrs["trackAuthors"] is not JsonValue bv || !bv.TryGetValue<bool>(out var b) || b;

    static string AuthorOf(JsonObject a, Entity? board) =>
        ((string?)a["author"])?.Trim() is { Length: > 0 } explicitAuthor
            ? explicitAuthor
            : board?.Str("defaultAuthor") is { Length: > 0 } def ? def : "User";

    static void AppendAudit(JsonObject attrs, Entity? board, string author, string action, string? decision, string? summary, JsonObject? changes = null)
    {
        if (board != null && !TracksAuthors(board)) return;
        var log = attrs["auditLog"] as JsonArray ?? new JsonArray();
        var entry = new JsonObject
        {
            ["seq"] = log.Count + 1,
            ["timestamp"] = DateTimeOffset.UtcNow.ToString("O"),
            ["author"] = author,
            ["action"] = action,
        };
        if (!string.IsNullOrWhiteSpace(decision)) entry["decision"] = decision.Trim();
        if (!string.IsNullOrWhiteSpace(summary)) entry["summary"] = summary.Trim();
        if (changes is { Count: > 0 }) entry["changes"] = changes;
        log.Add((JsonNode)entry);
        attrs["auditLog"] = log;
    }

    static List<Vec2> ParsePolygon(JsonNode? node)
    {
        if (node is not JsonArray arr || arr.Count < 3)
            throw new CommandException("A cell polygon needs at least 3 [x, y] points.");
        var pts = new List<Vec2>(arr.Count);
        foreach (var item in arr)
            pts.Add(Args.TryPoint(item) ?? throw new CommandException("Each polygon vertex must be [x, y]."));
        return pts;
    }

    static JsonArray PolyToJson(IReadOnlyList<Vec2> pts) =>
        new(pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 4), Math.Round(p.Y, 4))).ToArray());

    static double PolygonArea(IReadOnlyList<Vec2> pts)
    {
        if (pts.Count < 3) return 0;
        double sum = 0;
        for (var i = 0; i < pts.Count; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % pts.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return Math.Abs(sum) * 0.5;
    }

    static Vec2 PolygonCentroid(IReadOnlyList<Vec2> pts)
    {
        if (pts.Count == 0) return new Vec2(0, 0);
        double sx = 0, sy = 0;
        foreach (var p in pts) { sx += p.X; sy += p.Y; }
        return new Vec2(sx / pts.Count, sy / pts.Count);
    }

    static (long, long, long, long) CanonicalEdgeKey(Vec2 a, Vec2 b)
    {
        // Quantize to 1 cm (0.01 m) so loose touching cells snap cleanly into shared edges.
        long ax = (long)Math.Round(a.X * 100), ay = (long)Math.Round(a.Y * 100);
        long bx = (long)Math.Round(b.X * 100), by = (long)Math.Round(b.Y * 100);
        return (ax < bx || (ax == bx && ay <= by)) ? (ax, ay, bx, by) : (bx, by, ax, ay);
    }

    /// <summary>
    /// Decomposes a board's touching cells into outer Shell silhouette edges, interior partition edges,
    /// cell adjacency pairs, and Room specifications.
    /// </summary>
    public static JsonObject AnalyzeCellComplex(IModelView m, string boardId)
    {
        var cells = m.OfClass(CellClass).Where(c => c.Str("boardId") == boardId).ToList();
        var edgeOwners = new Dictionary<(long, long, long, long), (Vec2 A, Vec2 B, List<Entity> Owners)>();
        var roomsArr = new JsonArray();
        double totalArea = 0;

        foreach (var cell in cells)
        {
            var pts = (cell.Attrs["polygon"] as JsonArray)?.Select(Args.TryPoint).OfType<Vec2>().ToList() ?? [];
            if (pts.Count < 3) continue;
            var area = PolygonArea(pts);
            var centroid = PolygonCentroid(pts);
            totalArea += area;

            for (var i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                if ((b - a).Length < 1e-4) continue;
                var key = CanonicalEdgeKey(a, b);
                if (!edgeOwners.TryGetValue(key, out var rec))
                    edgeOwners[key] = rec = (a, b, []);
                if (!rec.Owners.Contains(cell)) rec.Owners.Add(cell);
            }

            var roomObj = new JsonObject
            {
                ["cellId"] = cell.Id,
                ["name"] = cell.Name,
                ["function"] = cell.Str("function") ?? "General",
                ["status"] = cell.Str("status") ?? "draft",
                ["area"] = Math.Round(area, 3),
                ["centroid"] = new JsonArray(Math.Round(centroid.X, 4), Math.Round(centroid.Y, 4)),
                ["polygon"] = PolyToJson(pts),
                ["roomConfig"] = cell.Attrs["roomConfig"]?.DeepClone() ?? new JsonObject(),
            };
            roomsArr.Add((JsonNode)roomObj);
        }

        var shellEdges = new JsonArray();
        var interiorEdges = new JsonArray();
        var adjPairs = new HashSet<(string, string)>();
        var adjacencies = new JsonArray();

        foreach (var (_, (a, b, owners)) in edgeOwners)
        {
            var segObj = new JsonObject
            {
                ["a"] = new JsonArray(Math.Round(a.X, 4), Math.Round(a.Y, 4)),
                ["b"] = new JsonArray(Math.Round(b.X, 4), Math.Round(b.Y, 4)),
                ["length"] = Math.Round((b - a).Length, 4),
                ["cellIds"] = new JsonArray(owners.Select(o => (JsonNode)o.Id).ToArray()),
            };
            if (owners.Count == 1)
            {
                segObj["role"] = "shell";
                shellEdges.Add((JsonNode)segObj);
            }
            else
            {
                segObj["role"] = "partition";
                interiorEdges.Add((JsonNode)segObj);
                for (var i = 0; i < owners.Count; i++)
                    for (var j = i + 1; j < owners.Count; j++)
                    {
                        var u = owners[i].Id;
                        var v = owners[j].Id;
                        var pair = string.CompareOrdinal(u, v) < 0 ? (u, v) : (v, u);
                        if (adjPairs.Add(pair))
                        {
                            adjacencies.Add((JsonNode)new JsonObject
                            {
                                ["fromCellId"] = owners[i].Id,
                                ["fromName"] = owners[i].Name,
                                ["toCellId"] = owners[j].Id,
                                ["toName"] = owners[j].Name,
                                ["sharedLength"] = Math.Round((b - a).Length, 4),
                            });
                        }
                    }
            }
        }

        return new JsonObject
        {
            ["boardId"] = boardId,
            ["cellCount"] = roomsArr.Count,
            ["totalArea"] = Math.Round(totalArea, 3),
            ["shellEdges"] = shellEdges,
            ["interiorEdges"] = interiorEdges,
            ["adjacencies"] = adjacencies,
            ["rooms"] = roomsArr,
        };
    }

    static JsonObject BuildContext(IModelView m, Entity board, bool includeAudit)
    {
        var complex = AnalyzeCellComplex(m, board.Id);
        var notes = m.OfClass(NoteClass).Where(n => n.Str("boardId") == board.Id).ToList();
        var edges = m.OfClass(EdgeClass).Where(e => e.Str("boardId") == board.Id).ToList();
        var cells = m.OfClass(CellClass).Where(c => c.Str("boardId") == board.Id).ToList();

        var notesArr = new JsonArray();
        var decisionsArr = new JsonArray();
        foreach (var n in notes)
        {
            var obj = new JsonObject
            {
                ["id"] = n.Id,
                ["kind"] = n.Str("kind") ?? "note",
                ["title"] = n.Name,
                ["text"] = n.Str("text") ?? "",
                ["status"] = n.Str("status") ?? "open",
                ["tags"] = n.Attrs["tags"]?.DeepClone() ?? new JsonArray(),
                ["linkedCellIds"] = n.Attrs["linkedCellIds"]?.DeepClone() ?? new JsonArray(),
            };
            notesArr.Add((JsonNode)obj);
            if (n.Str("kind") == "decision") decisionsArr.Add(obj.DeepClone());
        }

        var edgesArr = new JsonArray();
        foreach (var e in edges)
        {
            edgesArr.Add((JsonNode)new JsonObject
            {
                ["id"] = e.Id,
                ["fromId"] = e.Str("fromId"),
                ["toId"] = e.Str("toId"),
                ["kind"] = e.Str("kind") ?? "flow",
                ["label"] = e.Str("label") ?? "",
                ["directed"] = e.Attrs["directed"] is not JsonValue dv || !dv.TryGetValue<bool>(out var d) || d,
            });
        }

        var auditArr = new JsonArray();
        if (includeAudit)
        {
            IEnumerable<Entity> allItems = [board, .. cells, .. notes, .. edges];
            foreach (var item in allItems)
            {
                if (item.Attrs["auditLog"] is not JsonArray log) continue;
                foreach (var entry in log)
                {
                    if (entry is not JsonObject eo) continue;
                    var row = (JsonObject)eo.DeepClone();
                    row["elementId"] = item.Id;
                    row["elementName"] = item.Name;
                    row["elementClass"] = item.Class;
                    auditArr.Add((JsonNode)row);
                }
            }
        }

        // Build concise Markdown narrative for AI Assistants & MCP prompts.
        var md = new StringBuilder();
        md.AppendLine($"# Ideation Board: {board.Name}");
        md.AppendLine($"- Track authors/decisions: {(TracksAuthors(board) ? "enabled" : "disabled")}");
        md.AppendLine($"- Cells: {complex["cellCount"]} | Total area: {complex["totalArea"]} m² | Shell edges: {(complex["shellEdges"] as JsonArray)?.Count ?? 0} | Interior partitions: {(complex["interiorEdges"] as JsonArray)?.Count ?? 0}");
        md.AppendLine();
        md.AppendLine("## Cells (Rooms)");
        foreach (var r in complex["rooms"] as JsonArray ?? [])
        {
            if (r is not JsonObject ro) continue;
            md.AppendLine($"- **{ro["name"]}** (`{ro["function"]}`, {ro["area"]} m², status: `{ro["status"]}`)");
        }
        if ((complex["adjacencies"] as JsonArray)?.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Touching Adjacencies");
            foreach (var adj in complex["adjacencies"] as JsonArray ?? [])
            {
                if (adj is not JsonObject ao) continue;
                md.AppendLine($"- {ao["fromName"]} ↔ {ao["toName"]} (shared wall: {ao["sharedLength"]} m)");
            }
        }
        if (notesArr.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Notes, Logic Nodes & Decisions");
            foreach (var n in notesArr)
            {
                if (n is not JsonObject no) continue;
                md.AppendLine($"- [{no["kind"]}] **{no["title"]}** ({no["status"]}): {no["text"]}");
            }
        }
        if (edgesArr.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Logic Connectors");
            foreach (var e in edgesArr)
            {
                if (e is not JsonObject eo) continue;
                var arrow = eo["directed"]!.GetValue<bool>() ? "→" : "↔";
                md.AppendLine($"- `{eo["fromId"]}` {arrow} `{eo["toId"]}` ({eo["kind"]}: {eo["label"]})");
            }
        }
        if (includeAudit && auditArr.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Author & Decision Audit Log");
            foreach (var row in auditArr)
            {
                if (row is not JsonObject ao) continue;
                var dec = (string?)ao["decision"] is { Length: > 0 } d ? $" | Decision: {d}" : "";
                md.AppendLine($"- [{ao["author"]}] {ao["action"]} on **{ao["elementName"]}**{dec}");
            }
        }

        return new JsonObject
        {
            ["board"] = new JsonObject
            {
                ["id"] = board.Id,
                ["name"] = board.Name,
                ["storeyId"] = board.Str("storeyId"),
                ["trackAuthors"] = TracksAuthors(board),
            },
            ["complex"] = complex,
            ["notes"] = notesArr,
            ["decisions"] = decisionsArr,
            ["logicEdges"] = edgesArr,
            ["auditLog"] = auditArr,
            ["markdown"] = md.ToString(),
        };
    }

    public static void Register(IModuleRegistry r)
    {
        r.Command("board.create", "Create ideation board", (ctx, a) =>
        {
            var name = ((string?)a["name"])?.Trim();
            if (string.IsNullOrEmpty(name)) name = $"Ideation Board {ctx.Model.OfClass(BoardClass).Count() + 1}";
            var track = a["trackAuthors"] is not JsonValue tv || !tv.TryGetValue<bool>(out var tb) || tb;
            var author = ((string?)a["author"])?.Trim() is { Length: > 0 } au ? au : "User";
            var attrs = new JsonObject
            {
                ["trackAuthors"] = track,
                ["defaultAuthor"] = author,
                ["createdAt"] = DateTimeOffset.UtcNow.ToString("O"),
            };
            if ((string?)a["storeyId"] is { Length: > 0 } sid) attrs["storeyId"] = sid;
            if (track) AppendAudit(attrs, null, author, "createBoard", (string?)a["decision"], $"Created board {name}");
            var entity = new Entity(ctx.NewId(), BoardClass, name, attrs);
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id, ["name"] = entity.Name, ["trackAuthors"] = track };
        });

        r.Command("board.setAuditTracking", "Toggle board author & decision tracking", (ctx, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.setAuditTracking needs boardId.");
            var board = ctx.Model.Get(boardId) is { Class: BoardClass } b ? b : throw new CommandException("Board not found.");
            var enabled = a["enabled"] is JsonValue ev && ev.TryGetValue<bool>(out var eb) ? eb : throw new CommandException("Say enabled: true or false.");
            var author = AuthorOf(a, board);
            var attrs = board.CloneAttrs();
            var prev = TracksAuthors(board);
            attrs["trackAuthors"] = enabled;
            if (enabled) AppendAudit(attrs, null, author, "setAuditTracking", (string?)a["decision"], $"Audit tracking changed {prev} -> {enabled}");
            ctx.Replace(board.With(attrs: attrs));
            return new JsonObject { ["boardId"] = boardId, ["trackAuthors"] = enabled };
        });

        r.Command("board.addCell", "Add ideation cell", (ctx, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.addCell needs boardId.");
            var board = ctx.Model.Get(boardId) is { Class: BoardClass } b ? b : throw new CommandException("Board not found.");
            var poly = ParsePolygon(a["polygon"]);
            var name = ((string?)a["name"])?.Trim();
            if (string.IsNullOrEmpty(name)) name = $"Cell {ctx.Model.OfClass(CellClass).Count(c => c.Str("boardId") == boardId) + 1}";
            var fn = ((string?)a["function"])?.Trim() is { Length: > 0 } f ? f : "Room";
            var author = AuthorOf(a, board);
            var attrs = new JsonObject
            {
                ["boardId"] = boardId,
                ["function"] = fn,
                ["polygon"] = PolyToJson(poly),
                ["color"] = (string?)a["color"] ?? "#d8e9ff",
                ["status"] = "draft",
                ["roomConfig"] = a["roomConfig"] is JsonObject rc ? rc.DeepClone() : new JsonObject(),
            };
            AppendAudit(attrs, board, author, "addCell", (string?)a["decision"], $"Added cell {name} ({fn}, {Math.Round(PolygonArea(poly), 2)} m²)");
            var entity = new Entity(ctx.NewId(), CellClass, name, attrs);
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id, ["area"] = Math.Round(PolygonArea(poly), 3) };
        });

        r.Command("board.updateCell", "Update ideation cell", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("board.updateCell needs id.");
            var cell = ctx.Model.Get(id) is { Class: CellClass } c ? c : throw new CommandException("Cell not found.");
            var board = ctx.Model.Get(cell.Str("boardId") ?? "");
            var author = AuthorOf(a, board);
            var attrs = cell.CloneAttrs();
            var changes = new JsonObject();
            var name = cell.Name;

            if ((string?)a["name"] is { Length: > 0 } newName && newName.Trim() != cell.Name)
            {
                changes["name"] = new JsonObject { ["from"] = cell.Name, ["to"] = newName.Trim() };
                name = newName.Trim();
            }
            if ((string?)a["function"] is { Length: > 0 } newFn && newFn.Trim() != cell.Str("function"))
            {
                changes["function"] = new JsonObject { ["from"] = cell.Str("function"), ["to"] = newFn.Trim() };
                attrs["function"] = newFn.Trim();
            }
            if (a["polygon"] is not null)
            {
                var poly = ParsePolygon(a["polygon"]);
                changes["area"] = new JsonObject { ["to"] = Math.Round(PolygonArea(poly), 3) };
                attrs["polygon"] = PolyToJson(poly);
            }
            if (a["roomConfig"] is JsonObject rc)
            {
                changes["roomConfig"] = new JsonObject { ["updated"] = true };
                attrs["roomConfig"] = rc.DeepClone();
            }
            if ((string?)a["status"] is { Length: > 0 } st)
            {
                if (!ValidStatuses.Contains(st)) throw new CommandException($"Status must be one of: {string.Join(", ", ValidStatuses)}.");
                if (st != cell.Str("status")) changes["status"] = new JsonObject { ["from"] = cell.Str("status"), ["to"] = st };
                attrs["status"] = st;
            }
            if ((string?)a["color"] is { Length: > 0 } col) attrs["color"] = col;

            AppendAudit(attrs, board, author, "updateCell", (string?)a["decision"], $"Updated cell {name}", changes);
            ctx.Replace(cell.With(name: name, attrs: attrs));
            return new JsonObject { ["id"] = cell.Id, ["status"] = (string?)attrs["status"] };
        });

        r.Command("board.addNote", "Add board note or decision card", (ctx, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.addNote needs boardId.");
            var board = ctx.Model.Get(boardId) is { Class: BoardClass } b ? b : throw new CommandException("Board not found.");
            var kind = (string?)a["kind"] ?? "note";
            if (!ValidNoteKinds.Contains(kind)) throw new CommandException($"Note kind must be one of: {string.Join(", ", ValidNoteKinds)}.");
            var title = ((string?)a["title"])?.Trim() is { Length: > 0 } t ? t : kind == "decision" ? "Decision" : "Note";
            var text = (string?)a["text"] ?? "";
            var author = AuthorOf(a, board);
            var attrs = new JsonObject
            {
                ["boardId"] = boardId,
                ["kind"] = kind,
                ["text"] = text,
                ["x"] = Json.Number(a["x"]) ?? 0.0,
                ["y"] = Json.Number(a["y"]) ?? 0.0,
                ["color"] = (string?)a["color"] ?? (kind == "decision" ? "#fde68a" : "#fef9c3"),
                ["status"] = (string?)a["status"] ?? "open",
                ["tags"] = a["tags"] is JsonArray tg ? tg.DeepClone() : new JsonArray(),
                ["linkedCellIds"] = a["linkedCellIds"] is JsonArray lc ? lc.DeepClone() : new JsonArray(),
            };
            AppendAudit(attrs, board, author, "addNote", (string?)a["decision"] ?? (kind == "decision" ? text : null), $"Added {kind}: {title}");
            var entity = new Entity(ctx.NewId(), NoteClass, title, attrs);
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id, ["kind"] = kind };
        });

        r.Command("board.connect", "Connect board items", (ctx, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.connect needs boardId.");
            var board = ctx.Model.Get(boardId) is { Class: BoardClass } b ? b : throw new CommandException("Board not found.");
            var fromId = (string?)a["fromId"] ?? throw new CommandException("board.connect needs fromId.");
            var toId = (string?)a["toId"] ?? throw new CommandException("board.connect needs toId.");
            if (ctx.Model.Get(fromId) == null || ctx.Model.Get(toId) == null) throw new CommandException("Connected board items must exist.");
            var kind = (string?)a["kind"] ?? "flow";
            if (!ValidEdgeKinds.Contains(kind)) throw new CommandException($"Edge kind must be one of: {string.Join(", ", ValidEdgeKinds)}.");
            var label = (string?)a["label"] ?? "";
            var directed = a["directed"] is not JsonValue dv || !dv.TryGetValue<bool>(out var d) || d;
            var author = AuthorOf(a, board);
            var attrs = new JsonObject
            {
                ["boardId"] = boardId,
                ["fromId"] = fromId,
                ["toId"] = toId,
                ["kind"] = kind,
                ["label"] = label,
                ["directed"] = directed,
            };
            AppendAudit(attrs, board, author, "connect", (string?)a["decision"], $"Connected {fromId} -> {toId} ({kind})");
            var entity = new Entity(ctx.NewId(), EdgeClass, string.IsNullOrWhiteSpace(label) ? $"{kind} edge" : label, attrs);
            ctx.Add(entity);
            return new JsonObject { ["id"] = entity.Id };
        });

        r.Command("board.removeItem", "Remove board item", (ctx, a) =>
        {
            var id = (string?)a["id"] ?? throw new CommandException("board.removeItem needs id.");
            var item = ctx.Model.Get(id) ?? throw new CommandException("Board item not found.");
            if (item.Class is not (CellClass or NoteClass or EdgeClass))
                throw new CommandException("Item is not a board cell, note, or connector.");
            var board = ctx.Model.Get(item.Str("boardId") ?? "");
            if (board != null && TracksAuthors(board))
            {
                var ba = board.CloneAttrs();
                AppendAudit(ba, board, AuthorOf(a, board), "removeItem", (string?)a["reason"], $"Removed {item.Class} {item.Name} ({item.Id})");
                ctx.Replace(board.With(attrs: ba));
            }
            ctx.Remove(id);
            return new JsonObject { ["removed"] = id };
        });

        r.Query("board.toShell", (q, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.toShell needs boardId.");
            if (q.Model.Get(boardId) is not { Class: BoardClass }) throw new CommandException("Board not found.");
            return AnalyzeCellComplex(q.Model, boardId);
        });

        r.Query("board.context", (q, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.context needs boardId.");
            var board = q.Model.Get(boardId) is { Class: BoardClass } b ? b : throw new CommandException("Board not found.");
            var includeAudit = a["includeAudit"] is not JsonValue iv || !iv.TryGetValue<bool>(out var ib) || ib;
            return BuildContext(q.Model, board, includeAudit);
        });

        r.Query("board.auditLog", (q, a) =>
        {
            var boardId = (string?)a["boardId"] ?? throw new CommandException("board.auditLog needs boardId.");
            var board = q.Model.Get(boardId) is { Class: BoardClass } b ? b : throw new CommandException("Board not found.");
            var filterElement = (string?)a["elementId"];
            var filterAuthor = (string?)a["author"];
            var onlyDecisions = a["onlyDecisions"] is JsonValue dv && dv.TryGetValue<bool>(out var od) && od;

            var ctxObj = BuildContext(q.Model, board, includeAudit: true);
            var filtered = new JsonArray();
            foreach (var item in ctxObj["auditLog"] as JsonArray ?? [])
            {
                if (item is not JsonObject eo) continue;
                if (!string.IsNullOrWhiteSpace(filterElement) && (string?)eo["elementId"] != filterElement) continue;
                if (!string.IsNullOrWhiteSpace(filterAuthor) && !string.Equals((string?)eo["author"], filterAuthor, StringComparison.OrdinalIgnoreCase)) continue;
                if (onlyDecisions && string.IsNullOrWhiteSpace((string?)eo["decision"])) continue;
                filtered.Add(eo.DeepClone());
            }
            return new JsonObject { ["boardId"] = boardId, ["trackAuthors"] = TracksAuthors(board), ["entries"] = filtered };
        });

        r.Query("board.list", (q, _) =>
        {
            var arr = new JsonArray();
            foreach (var b in q.Model.OfClass(BoardClass))
            {
                arr.Add((JsonNode)new JsonObject
                {
                    ["id"] = b.Id,
                    ["name"] = b.Name,
                    ["storeyId"] = b.Str("storeyId"),
                    ["trackAuthors"] = TracksAuthors(b),
                    ["cells"] = q.Model.OfClass(CellClass).Count(c => c.Str("boardId") == b.Id),
                    ["notes"] = q.Model.OfClass(NoteClass).Count(n => n.Str("boardId") == b.Id),
                });
            }
            return new JsonObject { ["boards"] = arr };
        });
    }
}
