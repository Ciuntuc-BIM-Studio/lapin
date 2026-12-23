using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// An ideation board and what is on it (PR #278 rebuilt as the open module <c>ideation</c>). All four are resources of the
/// project, never elements: nothing of them is drawn in 3D or in plan, nothing goes to IFC; what the board builds (a shell, its
/// walls and rooms) does.
/// <list type="bullet">
/// <item><see cref="Class"/>: the board, <c>{storeyId?, levels?, log, logLimit?, logEntries?, logSeq?, shellId?, shellNeeds?}</c>;
/// <c>levels</c> the storeys it sketches (<see cref="IdeationLevels"/>), an item's own <c>storeyId</c> its level.</item>
/// <item><see cref="CellClass"/>: a room sketched as a polygon, <c>{ideationId, key, polygon: [[x, y], …], arcs?, function, status,
/// color, roomConfig}</c>; <c>key</c> is the room's id in the shell's programme, so a cell built again keeps its room. <c>arcs</c>
/// (decisions 4390–4399) is a rise per side as <see cref="ArcOutline"/> keeps them, absent when every side is straight, so a board
/// saved before reads unchanged; a cell edited since is kept anticlockwise.</item>
/// <item><see cref="NoteClass"/>: a sticky note, a decision card or a logic node, <c>{ideationId, kind, text, at: [x, y], status,
/// color, tags, linkedCellIds}</c>.</item>
/// <item><see cref="LinkClass"/>: a connector between two items of the same board, <c>{ideationId, fromId, toId, kind, label,
/// directed}</c>.</item>
/// </list>
/// </summary>
public static class Ideations
{
    public const string Class = "LapinIdeation";
    public const string CellClass = "LapinIdeationCell";
    public const string NoteClass = "LapinIdeationNote";
    public const string LinkClass = "LapinIdeationLink";
    /// <summary>The attribute an item names its board by.</summary>
    public const string BoardKey = "ideationId";

    public static readonly string[] Statuses = ["draft", "proposed", "approved", "locked"];
    public static readonly string[] NoteKinds = ["note", "decision", "logicNode"];
    public static readonly string[] LinkKinds = ["adjacency", "flow", "dependency", "decision"];

    public static bool IsItem(Entity e) => e.Class is CellClass or NoteClass or LinkClass;

    public static Entity Board(IModelView m, string? id) =>
        m.Get(id ?? "") is { Class: Class } b ? b : throw new CommandException("There is no such ideation board.");

    public static IEnumerable<Entity> Items(IModelView m, string boardId, string cls) => m.OfClass(cls).Where(e => e.Str(BoardKey) == boardId);
    public static IEnumerable<Entity> AllItems(IModelView m, string boardId) =>
        Items(m, boardId, CellClass).Concat(Items(m, boardId, NoteClass)).Concat(Items(m, boardId, LinkClass));

    /// <summary>The connectors that end on one of <paramref name="ids"/>.</summary>
    public static IEnumerable<Entity> LinksOf(IModelView m, IReadOnlySet<string> ids) =>
        m.OfClass(LinkClass).Where(l => ids.Contains(l.Str("fromId") ?? "") || ids.Contains(l.Str("toId") ?? ""));

    /// <summary>A cell's polygon as stored.</summary>
    public static List<Vec2> Polygon(Entity cell) =>
        (cell.Attrs["polygon"] as JsonArray)?.Select(Args.TryPoint).OfType<Vec2>().ToList() ?? [];

    /// <summary>A cell's outline, anticlockwise, with its sides' rises (none straight: all 0); as stored when it cannot be checked.</summary>
    public static CellShapes.Outline Shape(Entity cell)
    {
        var pts = Polygon(cell);
        var rises = ArcOutline.Rises(cell.Attrs[ArcOutline.Key], pts.Count);
        try { return CellShapes.Of(pts, rises); }
        catch (CommandException) { return new(pts, rises ?? new double[pts.Count]); }
    }

    /// <summary>A cell's outline as drawn and measured: each arc in chords by the one rule (<see cref="Chords"/>).</summary>
    public static List<Vec2> Points(CellShapes.Outline o) => ArcOutline.Points(o.Corners, o.Rises);

    /// <summary>An outline written into a cell's attributes: its corners and, when a side is an arc, the rises.</summary>
    public static void Write(JsonObject attrs, CellShapes.Outline o)
    {
        attrs["polygon"] = PolyJson(o.Corners);
        ArcOutline.Write(attrs, o.Rises);
    }

    /// <summary>
    /// An outline as a command gives it: <c>polygon</c> (three corners at least, a closing corner equal to the first dropped) and
    /// <c>arcs</c> (a rise per side, ArcOutline's convention), or <c>rect: [x, y, width, depth]</c>; made anticlockwise, with an area.
    /// </summary>
    public static CellShapes.Outline ParseShape(JsonObject a, double[]? was = null)
    {
        List<Vec2> pts;
        if (a["rect"] is JsonArray { Count: 4 } rc && rc.Select(Json.Number).ToList() is var v && v.All(x => x is { } d && double.IsFinite(d)))
        {
            var (x, y, w, d) = (v[0]!.Value, v[1]!.Value, v[2]!.Value, v[3]!.Value);
            if (!(Math.Abs(w) >= 0.01 && Math.Abs(d) >= 0.01)) throw new CommandException("A rectangle's width and depth are a centimetre at least.");
            pts = [new(x, y), new(x + w, y), new(x + w, y + d), new(x, y + d)];
        }
        else
        {
            if (a["polygon"] is not JsonArray arr) throw new CommandException("A cell is a polygon: [[x, y], …], three corners at least (or rect: [x, y, width, depth]).");
            pts = new List<Vec2>(arr.Count);
            foreach (var item in arr) pts.Add(Args.TryPoint(item) ?? throw new CommandException("Each corner of a cell is [x, y], in metres."));
        }
        var rises = ArcOutline.RisesArg(a["arcs"], pts.Count, was);
        if (rises == null) ParsePolygon(PolyJson(pts));
        var o = CellShapes.Of(pts, rises);
        if (o.Area < 0.01) throw new CommandException("A cell has an area: its corners are on one line.");
        return o;
    }

    /// <summary>A polygon as a command gives it: three corners at least, a closing corner equal to the first dropped, an area.</summary>
    public static List<Vec2> ParsePolygon(JsonNode? node)
    {
        if (node is not JsonArray arr) throw new CommandException("A cell is a polygon: [[x, y], …], three corners at least.");
        var pts = new List<Vec2>(arr.Count);
        foreach (var item in arr)
        {
            var p = Args.TryPoint(item) ?? throw new CommandException("Each corner of a cell is [x, y], in metres.");
            if (pts.Count == 0 || (p - pts[^1]).Length > 1e-6) pts.Add(p);
        }
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length <= 1e-6) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3) throw new CommandException("A cell is a polygon of three corners at least.");
        if (Math.Abs(Polygon2.SignedArea(pts)) < 0.01) throw new CommandException("A cell has an area: its corners are on one line.");
        return pts;
    }

    public static JsonArray PolyJson(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)Pt(p))]);
    public static JsonArray Pt(Vec2 p) => new(Math.Round(p.X, 4), Math.Round(p.Y, 4));

    public static double Area(IReadOnlyList<Vec2> pts) => pts.Count < 3 ? 0 : Math.Abs(Polygon2.SignedArea(pts));

    /// <summary>The area's centroid (the corners' mean for a polygon with no area).</summary>
    public static Vec2 Centroid(IReadOnlyList<Vec2> pts)
    {
        double a = 0, cx = 0, cy = 0;
        for (var i = 0; i < pts.Count; i++)
        {
            var (p, q) = (pts[i], pts[(i + 1) % pts.Count]);
            var cross = p.X * q.Y - q.X * p.Y;
            a += cross; cx += (p.X + q.X) * cross; cy += (p.Y + q.Y) * cross;
        }
        if (Math.Abs(a) < 1e-12) return pts.Count == 0 ? new Vec2(0, 0) : new Vec2(pts.Average(p => p.X), pts.Average(p => p.Y));
        return new Vec2(cx / (3 * a), cy / (3 * a));
    }

    /// <summary>The next free room key on a board: r1, r2, …</summary>
    public static string NextKey(IModelView m, string boardId)
    {
        var used = Items(m, boardId, CellClass).Select(c => c.Str("key")).OfType<string>().ToHashSet(StringComparer.Ordinal);
        for (var i = 1; ; i++) if (!used.Contains("r" + i)) return "r" + i;
    }

    public static bool Bool(JsonNode? n, bool fallback) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;

    /// <summary>A board's cells, notes and connectors as the interface draws them, with each cell's area and centroid worked out.</summary>
    public static JsonObject Read(IModelView m, Entity board)
    {
        var levels = IdeationLevels.Of(m, board);
        var primary = IdeationLevels.Primary(m, board);
        var complexes = IdeationLevels.Complexes(m, board, levels);
        var cells = new JsonArray();
        foreach (var c in Items(m, board.Id, CellClass))
        {
            var shape = Shape(c);
            var pts = Points(shape);
            cells.Add((JsonNode)new JsonObject
            {
                ["id"] = c.Id, ["name"] = c.Name, ["key"] = c.Str("key"), ["function"] = c.Str("function") ?? "Room", ["status"] = c.Str("status") ?? "draft",
                ["storeyId"] = IdeationLevels.LevelOf(c, primary),
                ["color"] = c.Str("color"), ["polygon"] = PolyJson(shape.Corners),
                ["arcs"] = new JsonArray([.. shape.Rises.Select(r => (JsonNode)Math.Round(r, 6))]),
                ["area"] = Math.Round(shape.Area, 3), ["centroid"] = Pt(Centroid(pts)),
                ["roomConfig"] = c.Attrs["roomConfig"]?.DeepClone() ?? new JsonObject(),
            });
        }
        var notes = new JsonArray();
        foreach (var n in Items(m, board.Id, NoteClass))
            notes.Add((JsonNode)new JsonObject
            {
                ["id"] = n.Id, ["title"] = n.Name, ["kind"] = n.Str("kind") ?? "note", ["storeyId"] = IdeationLevels.LevelOf(n, primary), ["text"] = n.Str("text") ?? "", ["status"] = n.Str("status") ?? "open",
                ["color"] = n.Str("color"), ["at"] = n.Attrs["at"]?.DeepClone() ?? new JsonArray(0, 0),
                ["tags"] = n.Attrs["tags"]?.DeepClone() ?? new JsonArray(), ["linkedCellIds"] = n.Attrs["linkedCellIds"]?.DeepClone() ?? new JsonArray(),
            });
        var links = new JsonArray();
        foreach (var l in Items(m, board.Id, LinkClass))
            links.Add((JsonNode)new JsonObject
            {
                ["id"] = l.Id, ["fromId"] = l.Str("fromId"), ["toId"] = l.Str("toId"), ["kind"] = l.Str("kind") ?? "flow", ["label"] = l.Str("label") ?? "",
                ["directed"] = Bool(l.Attrs["directed"], true),
            });
        return new JsonObject
        {
            ["id"] = board.Id, ["name"] = board.Name, ["storeyId"] = board.Str("storeyId"), ["log"] = IdeationLog.On(board),
            ["shellId"] = board.Str("shellId") is { } s && m.Get(s) != null ? s : null,
            ["levels"] = IdeationLevels.ToJson(m, board, levels, complexes),
            ["cells"] = cells, ["notes"] = notes, ["links"] = links,
            ["complex"] = IdeationLevels.ComplexJson(levels, complexes),
        };
    }
}
