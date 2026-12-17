using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// Outdoor spaces built (docs/plan-space-layout.md §1.4, §1.11, decisions 3584, 3591; stage 5): each one's settings (its kind,
/// covered, its floor, the fall, its open sides' railing or parapet; <see cref="OutdoorSpaces"/>) from <c>rules.outdoor</c> (by the
/// space's id or its kind), else what the user set on it in Properties before (kept across builds), else the defaults for where it
/// is; its floor and open sides worked out from the storey (open: toward the outside; against a room: the shell's core face) and
/// kept on it; its parts made. A terrace the storey comparison proposes (a part of the storey below the storey leaves uncovered,
/// with no outdoor space drawn on it) is said in the result's <c>terraces</c>, and built as an outdoor terrace with
/// <c>rules.terraces: "build"</c>.
/// </summary>
public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        readonly JsonArray _terraces = [];
        readonly Dictionary<string, JsonObject> _oldOutdoor = new(StringComparer.Ordinal);

        /// <summary>The old outdoor spaces' parts (their floors, railings and parapets) taken away, their ids by space and part.</summary>
        readonly Dictionary<string, Dictionary<string, string>> _oldParts = new(StringComparer.Ordinal);

        /// <summary>
        /// The old outdoor spaces' settings, to keep what the user changed in Properties; their parts taken away now, before the walls
        /// are made again (a parapet left standing would join the building's walls made after it and cut them short), their ids kept
        /// by space and part for the parts made again.
        /// </summary>
        void CaptureOutdoor(List<Entity> olds)
        {
            foreach (var e in olds.Where(OutdoorSpaces.Is))
            {
                _oldOutdoor[KeyOf(e)] = (JsonObject)e.Attrs.DeepClone();
                var parts = ctx.Model.AnyOrder.Where(x => x.Str(OutdoorSpaces.OfKey) == e.Id).ToList();
                _oldParts[e.Id] = parts.GroupBy(x => x.Str(OutdoorSpaces.PartKey) ?? x.Id).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);
                foreach (var x in parts.OrderBy(x => x.Class == IfcClass.Slab ? 1 : 0)) if (ctx.Model.Get(x.Id) != null) ctx.Remove(x.Id);
            }
        }

        /// <summary>Whether every cell of a space lies in a room of another storey (the one below or above).</summary>
        bool Covers(StoreyPlan? other, IEnumerable<(long X1, long Y1, long X2, long Y2)> rects) =>
            other != null && rects.All(r => other.OwnerAt((r.X1 + r.X2) / 2.0, (r.Y1 + r.Y2) / 2.0) is var o && o >= 0 && SpaceKinds.Inside(Prog(o).Kind));

        /// <summary>Whether every cell lies in a room (not an outdoor space) of a cut storey given as it is (<c>rules.raw[label]</c>).</summary>
        static bool RawCovers(JsonObject raw, IEnumerable<(long X1, long Y1, long X2, long Y2)> rects) =>
            rects.All(r =>
            {
                var p = new Vec2(Mm.M((r.X1 + r.X2) / 2), Mm.M((r.Y1 + r.Y2) / 2));
                return (raw["rooms"] as JsonArray ?? []).OfType<JsonObject>().Any(x => (string?)x["kind"] != SpaceKinds.Outdoor && x["outdoor"] == null && Polygon2.Contains(Pts(x["loop"]), p));
            });

        /// <summary>
        /// An outdoor space made (its IfcSpace EXTERNAL already drawn as <paramref name="id"/>): its settings written, its floor and
        /// open sides kept, its parts made.
        /// </summary>
        void Outdoor(int si, StoreyPlan s, string? spaceId, string kind, Loop outline, string id, string key, Entity storey, List<(Run Run, string Id)> built,
            IReadOnlyList<(long X1, long Y1, long X2, long Y2)>? rects = null, bool? overRoom = null)
        {
            var cells = rects ?? s.Spaces.First(x => x.Space.Id == spaceId).Rects;
            var below = si > 0 ? plan.Storeys[si - 1] : null;
            var above = si + 1 < plan.Storeys.Count ? plan.Storeys[si + 1] : null;
            // A storey next to it the text does not hold (a shell's cut storey): its rooms say what is under or over.
            bool Over(string? label, StoreyPlan? grid) => label != null && rules["raw"]?[label] is JsonObject raw ? RawCovers(raw, cells) : Covers(grid, cells);
            SettleOutdoor(spaceId, kind, Shift(outline, built, slabOut: false, core: true), OpenChains(s, outline), id, key,
                overRoom ?? Over(Beside(s.Name, -1), below), Over(Beside(s.Name, +1), above), si == 0 && Beside(s.Name, -1) == null);
        }

        /// <summary>
        /// An outdoor space's settings written (its kind, covered, floor, fall, edges: the rules', else the user's from before, else
        /// the defaults for where it is), its floor's outline and open sides kept on it, its parts made: on a grid storey or a cut one.
        /// </summary>
        void SettleOutdoor(string? spaceId, string kind, List<Vec2> floor, List<List<Vec2>> open, string id, string key, bool overRoom, bool covered, bool ground)
        {
            var defaults = OutdoorSpaces.Defaults(kind, overRoom, covered, ground);
            var given = rules["outdoor"] as JsonObject;
            var rule = (spaceId != null ? given?[spaceId] as JsonObject : null) ?? given?[kind] as JsonObject;
            var old = _oldOutdoor.GetValueOrDefault(key);
            var e = ctx.Model.Get(id)!;
            var attrs = e.CloneAttrs();
            var names = new Dictionary<string, string>
            {
                [OutdoorSpaces.KindKey] = "kind", [OutdoorSpaces.CoveredKey] = "covered", [OutdoorSpaces.SlabKey] = "slab", [OutdoorSpaces.FallKey] = "fall",
                [OutdoorSpaces.EdgeKey] = "edge", [OutdoorSpaces.EdgeHeightKey] = "edgeHeight",
            };
            foreach (var (attr, ruleName) in names)
            {
                // The rules first; else what the user set in Properties (a value other than the default it was built with); else the default.
                var fromRule = rule?[ruleName] ?? rule?[attr];
                var userSet = old?[attr] is { } ov && !JsonNode.DeepEquals(ov, (old[OutdoorSpaces.DefaultsKey] as JsonObject)?[attr]) ? ov : null;
                var value = fromRule ?? (attr == OutdoorSpaces.KindKey ? null : userSet) ?? defaults[attr];
                attrs[attr] = value?.DeepClone();
            }
            if (!SpaceKinds.OutdoorKinds.Contains((string?)attrs[OutdoorSpaces.KindKey] ?? "")) throw new CommandException($"An outdoor space is a {string.Join(", ", SpaceKinds.OutdoorKinds)}.");
            if (!OutdoorSpaces.SlabKinds.Contains((string?)attrs[OutdoorSpaces.SlabKey] ?? "")) throw new CommandException($"An outdoor space's floor is {string.Join(", ", OutdoorSpaces.SlabKinds)}.");
            if (!OutdoorSpaces.EdgeKinds.Contains((string?)attrs[OutdoorSpaces.EdgeKey] ?? "")) throw new CommandException($"An outdoor space's open sides take a {string.Join(", ", OutdoorSpaces.EdgeKinds)}.");
            attrs[OutdoorSpaces.DefaultsKey] = defaults;
            // The rules' railing look (decision 3811), for its railings now and when its settings change.
            if (rules["railing"] is JsonObject look) attrs[OutdoorSpaces.RailingKey] = look.DeepClone(); else attrs.Remove(OutdoorSpaces.RailingKey);
            attrs[OutdoorSpaces.PlanKey] = new JsonObject
            {
                ["outline"] = Points(floor),
                ["open"] = new JsonArray([.. open.Select(c => (JsonNode)Points(c))]),
                ["floorType"] = _floorType,
            };
            ctx.Replace(e.With(attrs: attrs, predefinedType: "EXTERNAL"));
            var parts = OutdoorSpaces.Settle(ctx, ctx.Model.Get(id)!, _floorType, _oldParts.GetValueOrDefault(id));
            foreach (var p in parts) Count(ctx.Model.Get(p)!.Class switch { IfcClass.Slab => "outdoorFloors", IfcClass.Wall => "parapets", _ => "outdoorRailings" });
        }

        /// <summary>
        /// The open sides of an outdoor space's outline (toward the outside, with nothing of the storey there), as polylines along it in
        /// its direction (the space on their left): each edge cut at the storey's grid so a side partly against a room is told apart.
        /// </summary>
        List<List<Vec2>> OpenChains(StoreyPlan s, Loop outline)
        {
            var subs = new List<(Pt A, Pt B, bool Open)>();
            var pts = outline.Points;
            for (var i = 0; i < pts.Count; i++)
            {
                var (a, b) = (pts[i], pts[(i + 1) % pts.Count]);
                var vertical = a.X == b.X;
                var cuts = (vertical ? s.Ys : s.Xs).Where(c => c > Math.Min(vertical ? a.Y : a.X, vertical ? b.Y : b.X) && c < Math.Max(vertical ? a.Y : a.X, vertical ? b.Y : b.X));
                var along = new List<long> { vertical ? a.Y : a.X };
                var forward = vertical ? b.Y > a.Y : b.X > a.X;
                along.AddRange(forward ? cuts.OrderBy(c => c) : cuts.OrderByDescending(c => c));
                along.Add(vertical ? b.Y : b.X);
                for (var j = 0; j + 1 < along.Count; j++)
                {
                    var (p, q) = vertical ? (new Pt(a.X, along[j]), new Pt(a.X, along[j + 1])) : (new Pt(along[j], a.Y), new Pt(along[j + 1], a.Y));
                    // The outside of the loop is on its right.
                    var (dx, dy) = (Math.Sign(q.X - p.X), Math.Sign(q.Y - p.Y));
                    var (mx, my) = ((p.X + q.X) / 2.0 + dy * 1.0, (p.Y + q.Y) / 2.0 - dx * 1.0);
                    subs.Add((p, q, s.OwnerAt(mx, my) < 0));
                }
            }
            var o = new List<List<Vec2>>();
            if (subs.Count == 0 || subs.All(x => !x.Open)) return o;
            // Start after a closed side, so a chain never wraps; all open: one closed chain.
            var start = subs.FindIndex(x => !x.Open) + 1;
            if (start == 0)
            {
                var ring = subs.Select(x => V(x.A)).Append(V(subs[0].A)).ToList();
                o.Add(Straight(ring));
                return o;
            }
            List<Vec2>? cur = null;
            for (var k = 0; k < subs.Count; k++)
            {
                var x = subs[(start + k) % subs.Count];
                if (!x.Open) { if (cur != null) o.Add(Straight(cur)); cur = null; continue; }
                cur ??= [V(x.A)];
                cur.Add(V(x.B));
            }
            if (cur != null) o.Add(Straight(cur));
            return o;
        }

        static List<Vec2> Straight(List<Vec2> pts)
        {
            var o = new List<Vec2>();
            foreach (var p in pts)
            {
                if (o.Count > 0 && (p - o[^1]).Length < 1e-9) continue;
                if (o.Count >= 2 && Math.Abs(Vec2.Cross(o[^1] - o[^2], p - o[^1])) < 1e-12) o[^1] = p;
                else o.Add(p);
            }
            return o;
        }

        /// <summary>The storey below's roof this storey leaves uncovered: said, and built as outdoor terraces when the rules say <c>terraces: "build"</c>.</summary>
        void Terraces(int si, StoreyPlan s, Entity storey, List<(Run Run, string Id)> built, JsonObject rooms, JsonArray areas)
        {
            var build = rules["terraces"] is JsonValue tv && ((tv.TryGetValue<string>(out var ts) && ts == "build") || (tv.TryGetValue<bool>(out var tb) && tb));
            // Over a storey the text does not hold (a shell's cut storey): the terraces against that storey, as the shell worked them out.
            if (rules["below"]?[s.Name] is JsonObject given)
            {
                var wallIds = built.Where(x => SegmentRoles.IsWall(x.Run.Role)).Select(x => x.Id).ToList();
                foreach (var t in (given["terraces"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    var key = (string)t["key"]!;
                    var loop = Pts(t["loop"]);
                    var entry = new JsonObject
                    {
                        ["storey"] = s.Name, ["below"] = (string?)given["below"], ["area"] = Math.Round(Json.Number(t["area"]) ?? 0, 3), ["outdoor"] = new JsonArray(),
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
                    var name = key[(key.IndexOf('|') + 1)..].Replace("#", "");
                    rooms[$"{s.Name}/{name}"] = id;
                    var measured = Rooms.Stored(ctx.Model.Get(id)!);
                    areas.Add((JsonNode)new JsonObject
                    {
                        ["storey"] = s.Name, ["space"] = name, ["id"] = id, ["name"] = "Terrace", ["kind"] = SpaceKinds.Outdoor,
                        ["target"] = null, ["axes"] = Math.Round(Json.Number(t["area"]) ?? 0, 3), ["net"] = measured == null ? null : Math.Round(measured.NetArea, 3),
                    });
                    Count("terraces");
                }
                return;
            }
            if (s.Comparison is not { } c) return;
            for (var i = 0; i < c.Terraces.Count; i++)
            {
                var (loop, outdoor) = c.Terraces[i];
                var made = build && outdoor.Count == 0;
                var entry = new JsonObject
                {
                    ["storey"] = s.Name, ["below"] = c.Below, ["area"] = Math.Round(loop.Area, 3), ["outdoor"] = new JsonArray([.. outdoor.Select(x => (JsonNode)x)]),
                    ["points"] = Points(loop.Points.Select(V)), ["built"] = made,
                };
                _terraces.Add((JsonNode)entry);
                if (!made) continue;
                var key = $"{s.Name}|terrace#{i + 1}";
                Wanted.Add(key);
                var id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", new JsonObject
                {
                    ["storeyId"] = storey.Id, ["points"] = Points(Shift(loop, built, slabOut: false)), ["name"] = "Terrace", ["function"] = "Terrace",
                }));
                // Its cells: the loop's own rectangles on the storey's grid.
                var rects = new List<(long, long, long, long)>();
                for (var x = 0; x + 1 < s.Xs.Length; x++)
                    for (var y = 0; y + 1 < s.Ys.Length; y++)
                        if (LayoutPlan.Contains(loop, (s.Xs[x] + s.Xs[x + 1]) / 2.0, (s.Ys[y] + s.Ys[y + 1]) / 2.0)) rects.Add((s.Xs[x], s.Ys[y], s.Xs[x + 1], s.Ys[y + 1]));
                Outdoor(si, s, null, "terrace", loop, id, key, storey, built, rects, overRoom: true);
                entry["id"] = id;
                rooms[$"{s.Name}/terrace{i + 1}"] = id;
                var measured = Rooms.Stored(ctx.Model.Get(id)!);
                areas.Add((JsonNode)new JsonObject
                {
                    ["storey"] = s.Name, ["space"] = $"terrace{i + 1}", ["id"] = id, ["name"] = "Terrace", ["kind"] = SpaceKinds.Outdoor,
                    ["target"] = null, ["axes"] = Math.Round(loop.Area, 3), ["net"] = measured == null ? null : Math.Round(measured.NetArea, 3),
                });
                Count("terraces");
            }
        }

        /// <summary>Parts of outdoor spaces the layout no longer has: taken away.</summary>
        void DropOrphanOutdoorParts()
        {
            foreach (var e in ctx.Model.AnyOrder.Where(e => e.Str(OutdoorSpaces.OfKey) is { } of && ctx.Model.Get(of) == null).OrderBy(e => e.Class == IfcClass.Slab ? 1 : 0).ToList())
                if (ctx.Model.Get(e.Id) != null) ctx.Remove(e.Id);
        }
    }
}
