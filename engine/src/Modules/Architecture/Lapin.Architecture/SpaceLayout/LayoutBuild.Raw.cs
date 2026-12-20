using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.Stairs;

namespace Lapin.Architecture.SpaceLayout;

public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        /// <summary>A cut storey's elements as built: its walls (with their role), its rooms by space.</summary>
        readonly Dictionary<string, List<(string Id, string Role)>> _rawWalls = new(StringComparer.Ordinal);

        /// <summary>The storeys in the order they stand (a shell's labels L1, L2…, its cut ones among them), else the plan's.</summary>
        List<string> LabelOrder() =>
            rules["raw"] is JsonObject { Count: > 0 } && rules["storeys"] is JsonObject map ? [.. map.Select(kv => kv.Key)] : [.. plan.Storeys.Select(s => s.Name)];

        /// <summary>The storey next to <paramref name="label"/> (<paramref name="by"/>: +1 above, -1 below) in <see cref="LabelOrder"/>, or null.</summary>
        string? Beside(string label, int by)
        {
            var order = LabelOrder();
            var i = order.IndexOf(label);
            return i < 0 || i + by < 0 || i + by >= order.Count ? null : order[i + by];
        }

        /// <summary>Whether a space is on a storey, a grid one or a cut one.</summary>
        bool HasSpace(string? label, string space) =>
            label != null && (plan.Storeys.FirstOrDefault(s => s.Name == label) is { } sp ? sp.Spaces.Any(x => x.Space.Id == space)
                : (rules["raw"]?[label]?["rooms"] as JsonArray ?? []).Any(r => (string?)r?["space"] == space));

        /// <summary>A storey's element in the model, by its label: a grid storey's (mapped in <see cref="Storeys"/>), a cut storey's own.</summary>
        Entity? StoreyOf(string? label) =>
            label == null ? null : _storeys.TryGetValue(label, out var id) ? ctx.Model.Get(id) : ctx.Model.Get((string?)rules["raw"]?[label]?["storeyId"] ?? "");

        /// <summary>
        /// Storeys given as they are (<c>rules.raw</c>, docs/plan-shell-volume.md stages 6 and their parity, decisions 3746, 3754: a
        /// shell's cut storeys, a leaning side or a diagonal knife the layout's grid cannot hold): <c>{label: {storeyId, ground, walls:
        /// [{key, a, b, role}], floors: [{key, loops}], voids: [loop], rooms: [{key, space, kind, at, name, function?, area, loop, sides:
        /// [{a, b, role, other}], outdoor?, open?, over?, covered?}], terraces: [{key, loop, area, open}]}}</c>. Walls of the role's type
        /// (a shell wall with the building on its left), railings, room separation lines and curtain walls by role; the floor out to
        /// the shell walls' core; the double heights' voids and the stair's void from the storey below; a room found in its walls from
        /// its point, an outdoor space drawn with its floor and edges; the terraces when the rules build them; the rooms' doors and
        /// windows by function or by the rules; the stair through to the storey above. Each keyed, so built again it keeps its id.
        /// </summary>
        void Raw(Dictionary<string, string> types, string slabType, JsonObject rooms, JsonArray areas)
        {
            if (rules["raw"] is not JsonObject raw) return;
            foreach (var label in LabelOrder())
            {
                if (raw[label] is not JsonObject st || ctx.Model.Get((string?)st["storeyId"] ?? "") is not { Class: IfcClass.BuildingStorey } storey) continue;
                var height = storey.Num("height", 3);
                var walls = _rawWalls[label] = [];
                foreach (var w in (st["walls"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var role = (string?)w["role"] ?? SegmentRoles.Partition;
                    var (p1, p2) = (Args.PointOf(w["a"]), Args.PointOf(w["b"]));
                    if ((p2 - p1).Length < 0.05) continue;
                    // An arc (a shaped storey's curved side, docs/plan-space-layout.md §1.12): its rise, as a wall's arc.
                    var rise = Json.Number(w["arc"]) ?? 0;
                    var along = rise != 0 ? new PathCurve(p1, p2, rise).Line(0, new PathCurve(p1, p2, rise).Length, 0) : [p1, p2];
                    var key = (string)w["key"]!;
                    Wanted.Add(key);
                    switch (role)
                    {
                        case var r when SegmentRoles.IsWall(r) && types.TryGetValue(r, out var type):
                        {
                            var args = new JsonObject { ["storeyId"] = storey.Id, ["typeId"] = type, ["x1"] = p1.X, ["y1"] = p1.Y, ["x2"] = p2.X, ["y2"] = p2.Y, ["height"] = height };
                            if (rise != 0) args[PathCurve.Key] = rise;
                            if (role != SegmentRoles.Partition) args[StructuralUsage.Key] = true;
                            var id = Make(key, IfcClass.Wall, () => Cmd("architecture.addWall", args));
                            Reattach(key, id);
                            walls.Add((id, role));
                            Count("walls");
                            break;
                        }
                        case SegmentRoles.Glazed:
                            Make(key, "IfcCurtainWall", () => Cmd("architecture.addCurtainWall", new JsonObject
                            {
                                ["storeyId"] = storey.Id, ["x1"] = p1.X, ["y1"] = p1.Y, ["x2"] = p2.X, ["y2"] = p2.Y, ["height"] = height, [PathCurve.Key] = rise,
                            }));
                            Count("curtainWalls");
                            break;
                        case SegmentRoles.Open:
                            Make(key, RoomDividers.Class, () => Cmd("architecture.addRoomDivider", Divider(storey.Id, along)));
                            Count("dividers");
                            break;
                        case SegmentRoles.Railing:
                            Make(key, Railings.Class, () => Railing(storey.Id, along));
                            Make(key + "|line", RoomDividers.Class, () => Cmd("architecture.addRoomDivider", Divider(storey.Id, along)));
                            Count("railings");
                            break;
                    }
                }
                var wallIds = walls.Where(x => SegmentRoles.IsWall(x.Role)).Select(x => x.Id).ToList();

                // The floor, out to the shell walls' core exterior face (as a grid storey's); the old single "floor" taken too.
                var slabs = new List<string>();
                var floorNodes = (st["floors"] as JsonArray)?.OfType<JsonObject>().ToList() ?? (st["floor"] is JsonObject one ? [one] : []);
                foreach (var floor in floorNodes)
                {
                    if (floor["loops"] is not JsonArray loops || loops.Count == 0) continue;
                    JsonObject args;
                    if (floor["arcs"] is JsonArray arcs)
                    {
                        // With arcs (a shaped storey's): each side moved to its wall's face, the arcs kept true.
                        double[] RisesOf(int i) => [.. (arcs.Count > i ? arcs[i] as JsonArray ?? [] : []).Select(x => Json.Number(x) ?? 0)];
                        var (oc, or) = ShiftArcs(Pts(loops[0]), RisesOf(0), wallIds, outward: true);
                        args = new JsonObject { ["storeyId"] = storey.Id, ["typeId"] = slabType, ["points"] = Points(oc), [ArcOutline.Key] = new JsonArray([.. or.Select(x => (JsonNode)x)]) };
                        if (loops.Count > 1)
                        {
                            var arcHoles = Enumerable.Range(1, loops.Count - 1).Select(i => ShiftArcs(Pts(loops[i]), RisesOf(i), wallIds, outward: true)).ToList();
                            args[OutlineHoles.Key] = new JsonArray([.. arcHoles.Select(h => (JsonNode)Points(h.Corners))]);
                            args[OutlineHoles.ArcsKey] = new JsonArray([.. arcHoles.Select(h => (JsonNode)new JsonArray([.. h.Rises.Select(x => (JsonNode)x)]))]);
                        }
                    }
                    else
                    {
                        var outer = ShiftPoly(Pts(loops[0]), wallIds, outward: true);
                        args = new JsonObject { ["storeyId"] = storey.Id, ["typeId"] = slabType, ["points"] = Points(outer) };
                        if (loops.Count > 1) args[OutlineHoles.Key] = new JsonArray([.. loops.Skip(1).Select(l => (JsonNode)Points(ShiftPoly(Pts(l), wallIds, outward: true)))]);
                    }
                    var key = (string?)floor["key"] ?? $"{label}|slab";
                    Wanted.Add(key);
                    var slab = Make(key, IfcClass.Slab, () => Cmd("architecture.addSlab", args));
                    slabs.Add(slab);
                    Reattach(key, slab);
                    Count("slabs");
                }
                // Its voids: the double heights, and the stair's block where the stair comes up from the storey below.
                var holes = new List<List<Vec2>>();
                foreach (var loop in (st["voids"] as JsonArray ?? []).OfType<JsonArray>()) holes.Add(ShiftPoly(Pts(loop), wallIds, outward: false));
                foreach (var r in (st["rooms"] as JsonArray ?? []).OfType<JsonObject>())
                    if ((string?)r["kind"] == SpaceKinds.Stair && HasSpace(Beside(label, -1), (string)r["space"]!))
                        holes.Add(ShiftPoly(Pts(r["loop"]), wallIds, outward: false));
                var nv = 0;
                foreach (var pts in holes)
                {
                    var mid = Polygon2.Centroid(pts);
                    var slab = slabs.FirstOrDefault(id => Polygon2.Contains(Slabs.Contour(ctx.Model.Get(id)!), mid));
                    if (slab == null) { _warnings.Add($"A void on {storey.Name} is over no floor: none made."); continue; }
                    var key = $"{label}|void|{nv++}";
                    Wanted.Add(key);
                    Make(key, IfcClass.OpeningElement, () => Cmd("architecture.addSlabOpening", new JsonObject { ["slabId"] = slab, ["points"] = Points(pts) }));
                    Count("voids");
                }

                // The rooms, found in their walls; the outdoor spaces drawn, with their floors and edges.
                var made = new List<(JsonObject Node, string Id)>();
                foreach (var r in (st["rooms"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var space = (string?)r["space"] ?? "";
                    var key = (string)r["key"]!;
                    var name = (string?)r["name"] ?? "";
                    string? id = null;
                    if (r["outdoor"] is JsonValue ov && ov.TryGetValue<bool>(out var isOut) && isOut)
                    {
                        var drawn = new JsonObject { ["storeyId"] = storey.Id, ["points"] = Points(ShiftPoly(Pts(r["loop"]), wallIds, outward: false)), ["name"] = name };
                        if ((string?)r["function"] is { Length: > 0 } f0) drawn["function"] = f0;
                        id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", drawn));
                        var kind = (plan.Layout.Programme.FirstOrDefault(p => p.Id == space)?.Function ?? "terrace").ToLowerInvariant();
                        SettleOutdoor(space, SpaceKinds.OutdoorKinds.Contains(kind) ? kind : "terrace", ShiftPoly(Pts(r["loop"]), wallIds, outward: false, core: true),
                            [.. (r["open"] as JsonArray ?? []).Select(Pts)], id, key, Bool(r["over"]), Bool(r["covered"]), Bool(st["ground"]));
                        Count("outdoor");
                    }
                    else
                    {
                        var at = Args.PointOf(r["at"]);
                        var args = new JsonObject { ["storeyId"] = storey.Id, ["x"] = at.X, ["y"] = at.Y, ["name"] = name };
                        if ((string?)r["function"] is { Length: > 0 } f) args["function"] = f;
                        try
                        {
                            id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", args));
                            MarkClearHeights(label, id);
                            Count("rooms");
                        }
                        catch (CommandException ex) { _warnings.Add($"„{space}” on {storey.Name}: {ex.Message}"); continue; }
                    }
                    rooms[$"{label}/{space}"] = id;
                    made.Add((r, id));
                    var programmed = plan.Layout.Programme.FirstOrDefault(p => p.Id == space);
                    var measured = Rooms.Live(ctx.Model.Get(id)!, ctx.Model, ctx.Services) ?? Rooms.Stored(ctx.Model.Get(id)!);
                    areas.Add((JsonNode)new JsonObject
                    {
                        ["storey"] = label, ["space"] = space, ["id"] = id, ["name"] = name, ["kind"] = (string?)r["kind"] ?? SpaceKinds.Room,
                        ["target"] = programmed?.Target, ["axes"] = Math.Round(Json.Number(r["area"]) ?? 0, 3),
                        ["net"] = measured == null ? null : Math.Round(NetOf(ctx.Model.Get(id)!, measured), 3),
                    });
                }

                // The storey below's roof this storey leaves uncovered: said, built as terraces when the rules say so.
                var build = rules["terraces"] is JsonValue tv && ((tv.TryGetValue<string>(out var ts) && ts == "build") || (tv.TryGetValue<bool>(out var tb) && tb));
                foreach (var t in (st["terraces"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var key = (string)t["key"]!;
                    var loop = Pts(t["loop"]);
                    var entry = new JsonObject
                    {
                        ["storey"] = label, ["below"] = Beside(label, -1), ["area"] = Math.Round(Json.Number(t["area"]) ?? 0, 3), ["outdoor"] = new JsonArray(),
                        ["points"] = Points(loop), ["built"] = build,
                    };
                    _terraces.Add((JsonNode)entry);
                    if (!build) continue;
                    Wanted.Add(key);
                    var id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", new JsonObject
                    {
                        ["storeyId"] = storey.Id, ["points"] = Points(ShiftPoly(loop, wallIds, outward: false)), ["name"] = "Terrace", ["function"] = "Terrace",
                    }));
                    SettleOutdoor(null, "terrace", ShiftPoly(loop, wallIds, outward: false, core: true), [.. (t["open"] as JsonArray ?? []).Select(Pts)], id, key, true, false, false);
                    entry["id"] = id;
                    rooms[$"{label}/{key[(key.IndexOf('|') + 1)..].Replace("#", "")}"] = id;
                    Count("terraces");
                }

                // The rooms' doors and windows, by function or by the rules, on their sides.
                foreach (var (r, id) in made)
                {
                    if ((string?)r["kind"] != SpaceKinds.Room || r["outdoor"] != null) continue;
                    var space = plan.Layout.Programme.FirstOrDefault(p => p.Id == (string?)r["space"]);
                    if (space == null) continue;
                    RoomOpeningsOf(label, space, Json.Number(r["area"]) ?? 0, id, RawSides(r), Bool(st["ground"]), wallIds);
                }

                // The stair, through to the storey above when its block goes on there.
                foreach (var (r, _) in made.Where(x => (string?)x.Node["kind"] == SpaceKinds.Stair))
                {
                    var space = (string)r["space"]!;
                    var up = Beside(label, +1);
                    if (!HasSpace(up, space) || StoreyOf(up) is not { } top) continue;
                    var outline = Pts(r["loop"]);
                    StairIn($"{label}|stair|{space}", label, space, storey, top, ShiftPoly(outline, wallIds, outward: false), outline.Count == 4);
                }
            }
        }

        /// <summary>A cut storey's space's sides, from its record (<c>sides: [{a, b, role, other}]</c>).</summary>
        List<Side> RawSides(JsonObject r)
        {
            var sides = new List<Side>();
            foreach (var x in (r["sides"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var (a, b) = (Args.PointOf(x["a"]), Args.PointOf(x["b"]));
                var role = (string?)x["role"] ?? SegmentRoles.Partition;
                var other = (string?)x["other"] is { } o && o != LayoutText.Outside ? plan.Layout.Programme.Select((p, i) => (p.Id, i)).Where(y => y.Id == o).Select(y => y.i).DefaultIfEmpty(-2).First() : -1;
                var d = b - a;
                sides.Add(new Side(a, b, role, other, role == SegmentRoles.Shell ? FacadeOf(a, b) : null, d.Length, (Math.Round(Math.Atan2(d.Y, d.X), 9), Math.Round(a.X, 6), Math.Round(a.Y, 6))));
            }
            return sides;
        }

        static bool Bool(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
        static List<Vec2> Pts(JsonNode? n) => n is JsonArray a ? [.. a.Select(Args.PointOf)] : [];

        /// <summary>
        /// A loop of any shape (its region on its left) with each side moved off its line by the wall built on it: out to the wall's
        /// face (<paramref name="outward"/>: a floor under its shell walls, to their core with no finish) or in to the face toward the
        /// region (with <paramref name="core"/>, its core's face); a side with no wall stays; corners where the moved sides meet.
        /// </summary>
        List<Vec2> ShiftPoly(IReadOnlyList<Vec2> pts, IReadOnlyList<string> walls, bool outward, bool core = false)
        {
            var n = pts.Count;
            var lines = new (Vec2 P, Vec2 D)[n];
            for (var i = 0; i < n; i++)
            {
                var (a, b) = (pts[i], pts[(i + 1) % n]);
                var dir = (b - a).Normalized();
                var right = new Vec2(dir.Y, -dir.X);
                var d = 0.0;
                Entity? best = null;
                var bestOverlap = 1e-3;
                foreach (var id in walls)
                {
                    if (ctx.Model.Get(id) is not { } w) continue;
                    var (ws, we) = (Walls.Start(w), Walls.End(w));
                    if (Math.Abs(Vec2.Cross(dir, ws - a)) > 1e-3 || Math.Abs(Vec2.Cross(dir, we - a)) > 1e-3) continue;
                    var (t0, t1) = (Vec2.Dot(ws - a, dir), Vec2.Dot(we - a, dir));
                    var overlap = Math.Min(Math.Max(t0, t1), (b - a).Length) - Math.Max(Math.Min(t0, t1), 0);
                    if (overlap > bestOverlap) (best, bestOverlap) = (w, overlap);
                }
                if (best != null)
                {
                    var same = Vec2.Dot(Walls.End(best) - Walls.Start(best), b - a) > 0;
                    var (left, rightFace) = Faces(best, outward || core);
                    d = outward ? (same ? rightFace : left) : -(same ? left : rightFace);
                }
                lines[i] = (a + right * d, dir);
            }
            var o = new List<Vec2>(n);
            for (var i = 0; i < n; i++)
            {
                var (p, q) = (lines[(i + n - 1) % n], lines[i]);
                var den = Vec2.Cross(p.D, q.D);
                if (Math.Abs(den) < 1e-9) { o.Add(q.P); continue; }
                var t = Vec2.Cross(q.P - p.P, q.D) / den;
                o.Add(p.P + p.D * t);
            }
            return o;
        }
    }
}
