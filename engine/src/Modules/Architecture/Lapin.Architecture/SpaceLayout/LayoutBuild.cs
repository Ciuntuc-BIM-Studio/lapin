using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.Stairs;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// A space layout built into the model (docs/plan-space-layout.md §1.2–1.5, §1.11; stage 1), one undo step, through the
/// architecture's own commands so what it makes is what the tools make:
/// <list type="bullet">
/// <item>walls on the runs whose role is a wall (shell, structural, partition), of the role's type (its thickness from the type),
/// their axis on the layout's line (the core, Lapin's layer rule), a shell wall with the building on its left so its exterior
/// faces out; structural ones ticked structural; joined as they are drawn (corners, T-junctions);</item>
/// <item>curtain walls on glazed runs, room separation lines on open runs, railings (and a separation line) on railing runs;</item>
/// <item>a floor on each storey's silhouette (its holes as holes), out to the shell's core exterior face, with the stair's void
/// where the stair goes on from the storey below;</item>
/// <item>each room an <c>IfcSpace</c> placed by a point in its walls (it then follows them, <c>RoomBounds</c>), named, with its
/// function; an outdoor space (decision 3591) an <c>IfcSpace</c> of its drawn outline, <c>PredefinedType = EXTERNAL</c>, its
/// kind in <c>outdoor</c> (written in Lapin_Intent);</item>
/// <item>rooms' doors and windows asked in the rules (<c>openings</c>), through the room configurator (<c>architecture.setRoomOpenings</c>).</item>
/// </list>
/// Everything it makes carries <c>spaceLayout {layout, key}</c>; built again, the last build's elements are taken away and each new
/// one takes the GlobalId of the old one of the same key (the spaces it lies between), else of a leftover old one of its class.
/// </summary>
public static class LayoutBuild
{
    /// <summary>The attribute a built element carries: {layout, key}.</summary>
    public const string Key = "spaceLayout";

    /// <summary>The default thickness of each role's wall (m), used when the rules name none.</summary>
    public static readonly IReadOnlyDictionary<string, double> DefaultThickness = new Dictionary<string, double>
    {
        [SegmentRoles.Shell] = 0.30, [SegmentRoles.Structural] = 0.25, [SegmentRoles.Partition] = 0.10,
    };
    public const double DefaultSlab = 0.20;

    static readonly string[] Facades = ["N", "S", "E", "W"];

    public static JsonObject Build(ICommandContext ctx, JsonObject a)
    {
        var text = (string?)a["text"] ?? throw new CommandException("Which layout? Give its text.");
        var rules = a["rules"] as JsonObject ?? new JsonObject();
        var plan = LayoutPlan.Of(text, SpaceLayouts.Inputs(a["inputs"]));
        if (!plan.Ok) throw new CommandException("The layout has errors: " + string.Join(" ", plan.Diagnostics.Where(d => d.Error).Take(3)));
        if (plan.Storeys.Count == 0) throw new CommandException("The layout has no storey.");
        var name = ((string?)a["name"] ?? (string?)rules["name"] ?? plan.Layout.Title)?.Trim() is { Length: > 0 } n ? n : "layout";
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Layouts are built in a session.");
        return new Builder(ctx, catalog, plan, rules, name).Run();
    }

    /// <summary>A command's context that gives the next new id asked for from a reserved one: the old element's GlobalId.</summary>
    sealed class KeyedContext(ICommandContext inner) : ICommandContext
    {
        string? _reserved;
        public void Reserve(string? id) => _reserved = id;
        public IModelView Model => inner.Model;
        public IReadOnlyList<Change<Entity>> EntityChanges => inner.EntityChanges;
        public IReadOnlyList<Change<Relation>> RelationChanges => inner.RelationChanges;
        public string NewId()
        {
            if (_reserved is { } r && inner.Model.Get(r) == null) { _reserved = null; return r; }
            return inner.NewId();
        }
        public void Add(Entity entity) => inner.Add(entity);
        public void Replace(Entity entity) => inner.Replace(entity);
        public void Remove(string id) => inner.Remove(id);
        public Relation Relate(string relationClass, string relating, string related) => inner.Relate(relationClass, relating, related);
        public void Unrelate(string relationClass, string related) => inner.Unrelate(relationClass, related);
        public void AddRelation(Relation relation) => inner.AddRelation(relation);
        public void ReplaceRelation(Relation relation) => inner.ReplaceRelation(relation);
        public void RemoveRelation(string id) => inner.RemoveRelation(id);
        public IServices Services => inner.Services;
        public ClassDescriptor? Describe(string ifcClass) => inner.Describe(ifcClass);
        public IQueryContext Query => inner.Query;
        public IDeliveries? Deliveries => inner.Deliveries;
        public Lapin.Platform.Cde.References.IReferenceFiles? ReferenceFiles => inner.ReferenceFiles;
    }

    sealed class Builder(ICommandContext ctx, ModuleCatalog catalog, LayoutPlan plan, JsonObject rules, string layoutName)
    {
        readonly KeyedContext kc = new(ctx);
        readonly Dictionary<string, (string Id, string Class)> _old = new(StringComparer.Ordinal);
        readonly Dictionary<string, Queue<string>> _leftover = new(StringComparer.Ordinal);
        readonly HashSet<string> _taken = new(StringComparer.Ordinal);
        readonly List<string> _warnings = [];
        readonly JsonObject _counts = new();
        int _kept;

        JsonObject? Cmd(string name, JsonObject args)
        {
            var entry = catalog.Command(name) ?? throw new CommandException($"This edition has no command „{name}”.");
            return entry.Handler(kc, args) as JsonObject;
        }

        void Count(string what) => _counts[what] = ((int?)_counts[what] ?? 0) + 1;

        /// <summary>One element made by <paramref name="create"/>, given the old GlobalId of its key (else a leftover of its class) and marked with its key.</summary>
        string Make(string key, string cls, Func<JsonObject?> create)
        {
            string? reserved = null;
            if (_old.TryGetValue(key, out var old) && old.Class == cls && !_taken.Contains(old.Id)) reserved = old.Id;
            else if (_leftover.TryGetValue(cls, out var q))
                while (q.Count > 0) { var x = q.Dequeue(); if (!_taken.Contains(x) && !_old.Any(o => o.Key != key && o.Value.Id == x && Wanted.Contains(o.Key))) { reserved = x; break; } }
            kc.Reserve(reserved);
            JsonObject? r;
            try { r = create(); }
            finally { kc.Reserve(null); }
            var id = (string?)r?["id"] ?? throw new CommandException($"The layout's {cls} for {key} was not made.");
            if (reserved != null && id == reserved) _kept++;
            _taken.Add(id);
            var e = ctx.Model.Get(id)!;
            var attrs = e.CloneAttrs();
            attrs[Key] = new JsonObject { ["layout"] = layoutName, ["key"] = key };
            ctx.Replace(e.With(attrs: attrs));
            return id;
        }

        /// <summary>The keys this build makes: an old id of one of them is kept for it, never given to another element.</summary>
        readonly HashSet<string> Wanted = new(StringComparer.Ordinal);

        public JsonObject Run()
        {
            // What the last build of this layout made: taken away, its ids kept to give again.
            var olds = ctx.Model.Entities.Where(e => e.Attrs[Key] is JsonObject o && (string?)o["layout"] == layoutName).ToList();
            foreach (var e in olds)
            {
                var key = (string?)((JsonObject)e.Attrs[Key]!)["key"] ?? e.Id;
                _old[key] = (e.Id, e.Class);
                (_leftover.TryGetValue(e.Class, out var q) ? q : _leftover[e.Class] = new()).Enqueue(e.Id);
            }
            foreach (var e in olds.OrderBy(e => e.Class == IfcClass.Wall ? 2 : e.Class == IfcClass.Slab ? 1 : 0))
                if (ctx.Model.Get(e.Id) != null) ctx.Remove(e.Id);
            foreach (var s in plan.Storeys)
            {
                foreach (var r in s.Runs) Wanted.Add(r.Key);
                foreach (var sp in s.Spaces) Wanted.Add($"{s.Name}|space|{sp.Space.Id}");
            }

            var types = Types();
            var slabType = SlabType();
            var storeys = Storeys();
            var rooms = new JsonObject();
            var areas = new JsonArray();
            StoreyPlan? below = null;
            foreach (var s in plan.Storeys)
            {
                var storey = ctx.Model.Get(storeys[s.Name])!;
                var height = storey.Num("height", 3);
                var built = new List<(Run Run, string Id)>();
                foreach (var run in s.Runs)
                {
                    var (p1, p2) = (V(run.A), V(run.B));
                    switch (run.Role)
                    {
                        case SegmentRoles.Shell or SegmentRoles.Structural or SegmentRoles.Partition:
                        {
                            var args = new JsonObject
                            {
                                ["storeyId"] = storey.Id, ["typeId"] = types[run.Role], ["x1"] = p1.X, ["y1"] = p1.Y, ["x2"] = p2.X, ["y2"] = p2.Y, ["height"] = height,
                            };
                            if (run.Role != SegmentRoles.Partition) args[StructuralUsage.Key] = true;
                            built.Add((run, Make(run.Key, IfcClass.Wall, () => Cmd("architecture.addWall", args))));
                            Count("walls");
                            break;
                        }
                        case SegmentRoles.Glazed:
                            built.Add((run, Make(run.Key, "IfcCurtainWall", () => Cmd("architecture.addCurtainWall", new JsonObject
                            {
                                ["storeyId"] = storey.Id, ["x1"] = p1.X, ["y1"] = p1.Y, ["x2"] = p2.X, ["y2"] = p2.Y, ["height"] = height,
                            }))));
                            Count("curtainWalls");
                            break;
                        case SegmentRoles.Open:
                            Make(run.Key, RoomDividers.Class, () => Cmd("architecture.addRoomDivider", Divider(storey.Id, p1, p2)));
                            Count("dividers");
                            break;
                        case SegmentRoles.Railing:
                            Make(run.Key, Railings.Class, () => Cmd("architecture.addRailing", new JsonObject
                            {
                                ["storeyId"] = storey.Id, ["points"] = new JsonArray(new JsonArray(p1.X, p1.Y), new JsonArray(p2.X, p2.Y)),
                            }));
                            Make(run.Key + "|line", RoomDividers.Class, () => Cmd("architecture.addRoomDivider", Divider(storey.Id, p1, p2)));
                            Count("railings");
                            break;
                    }
                }

                // The floor on the silhouette, out to the shell's core; the stair's void where the stair goes on from below.
                var slabs = new List<string>();
                var loops = s.Silhouette.Loops;
                var k = 0;
                foreach (var outer in loops.Where(l => !l.Hole))
                {
                    var holes = loops.Where(l => l.Hole && l.Points.Count(p => LayoutPlan.Contains(outer, p.X + 0.37, p.Y + 0.29)) * 2 > l.Points.Count).ToList();
                    var args = new JsonObject
                    {
                        ["storeyId"] = storey.Id, ["typeId"] = slabType,
                        ["points"] = Points(Shift(outer, built, slabOut: true)),
                    };
                    if (holes.Count > 0) args[OutlineHoles.Key] = new JsonArray([.. holes.Select(h => (JsonNode)Points(Shift(h, built, slabOut: true)))]);
                    var key = k++ == 0 ? $"{s.Name}|slab" : $"{s.Name}|slab#{k}";
                    Wanted.Add(key);
                    slabs.Add(Make(key, IfcClass.Slab, () => Cmd("architecture.addSlab", args)));
                    Count("slabs");
                }
                if (below != null && slabs.Count > 0)
                    foreach (var sp in s.Spaces.Where(x => x.Space.Kind == SpaceKinds.Stair && below.Spaces.Any(b => b.Space.Id == x.Space.Id)))
                        foreach (var loop in sp.Outline.Where(l => !l.Hole))
                        {
                            var pts = Shift(loop, built, slabOut: false);
                            var mid = new Vec2(pts.Average(p => p.X), pts.Average(p => p.Y));
                            var slab = slabs.FirstOrDefault(id => Polygon2.Contains(Slabs.Contour(ctx.Model.Get(id)!), mid));
                            if (slab == null) { _warnings.Add($"The stair „{sp.Space.Id}” on {s.Name} is not over a floor: no void made."); continue; }
                            var key = $"{s.Name}|void|{sp.Space.Id}";
                            Wanted.Add(key);
                            Make(key, IfcClass.OpeningElement, () => Cmd("architecture.addSlabOpening", new JsonObject { ["slabId"] = slab, ["points"] = Points(pts) }));
                            Count("voids");
                        }

                // The rooms, found in their walls; the outdoor spaces, drawn.
                foreach (var sp in s.Spaces)
                {
                    var key = $"{s.Name}|space|{sp.Space.Id}";
                    string id;
                    if (SpaceKinds.Inside(sp.Space.Kind)) id = Room(storey.Id, sp, key, built, s.Name);
                    else
                    {
                        var outline = sp.Outline.First(l => !l.Hole);
                        id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", new JsonObject
                        {
                            ["storeyId"] = storey.Id, ["points"] = Points(Shift(outline, built, slabOut: false)),
                            ["name"] = sp.Space.DisplayName, ["function"] = sp.Space.RoomFunction,
                        }));
                        var e = ctx.Model.Get(id)!;
                        var attrs = e.CloneAttrs();
                        attrs["outdoor"] = sp.Space.Function ?? "terrace";
                        ctx.Replace(e.With(attrs: attrs, predefinedType: "EXTERNAL"));
                        Count("outdoor");
                    }
                    rooms[$"{s.Name}/{sp.Space.Id}"] = id;
                    var measured = Rooms.Live(ctx.Model.Get(id)!, ctx.Model, ctx.Services) ?? Rooms.Stored(ctx.Model.Get(id)!);
                    areas.Add((JsonNode)new JsonObject
                    {
                        ["storey"] = s.Name, ["space"] = sp.Space.Id, ["id"] = id, ["name"] = sp.Space.DisplayName, ["kind"] = sp.Space.Kind,
                        ["target"] = sp.Space.Target, ["axes"] = Math.Round(sp.Area, 3), ["net"] = measured == null ? null : Math.Round(measured.NetArea, 3),
                    });
                }
                Openings(s, storey.Id, rooms, built);
                below = s;
            }

            double Sum(string kind) => areas.Where(x => (string?)x!["kind"] is { } k2 && (kind == SpaceKinds.Outdoor ? k2 == kind : k2 != SpaceKinds.Outdoor)).Sum(x => Json.Number(x!["net"]) ?? 0);
            var warnings = new JsonArray([.. plan.Diagnostics.Where(d => !d.Error).Select(d => (JsonNode)d.ToString()), .. _warnings.Select(w => (JsonNode)w)]);
            return new JsonObject
            {
                ["layout"] = layoutName,
                ["storeys"] = new JsonObject([.. storeys.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))]),
                ["types"] = new JsonObject([.. types.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))]),
                ["counts"] = _counts,
                ["rooms"] = rooms,
                ["areas"] = areas,
                ["roomArea"] = Math.Round(Sum(SpaceKinds.Room), 3),
                ["outdoorArea"] = Math.Round(Sum(SpaceKinds.Outdoor), 3),
                ["replaced"] = olds.Count,
                ["keptIds"] = _kept,
                ["warnings"] = warnings,
            };
        }

        static Vec2 V(Pt p) => new(Mm.M(p.X), Mm.M(p.Y));
        static JsonArray Points(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);
        static JsonObject Divider(string storeyId, Vec2 a, Vec2 b) => new() { ["storeyId"] = storeyId, ["kind"] = "line", ["points"] = new JsonArray(new JsonArray(a.X, a.Y), new JsonArray(b.X, b.Y)) };

        /// <summary>A room placed by a point in its walls; drawn on its outline (inside the walls' faces) when its walls do not close round it.</summary>
        string Room(string storeyId, SpacePlan sp, string key, List<(Run Run, string Id)> built, string storeyName)
        {
            var seed = V(sp.Seed);
            var args = new JsonObject { ["storeyId"] = storeyId, ["x"] = seed.X, ["y"] = seed.Y, ["name"] = sp.Space.DisplayName };
            if (sp.Space.RoomFunction is { Length: > 0 } f) args["function"] = f;
            try
            {
                var id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", args));
                Count("rooms");
                return id;
            }
            catch (CommandException ex)
            {
                _warnings.Add($"„{sp.Space.Id}” on {storeyName}: {ex.Message} Drawn on its outline instead.");
                var drawn = new JsonObject { ["storeyId"] = storeyId, ["points"] = Points(Shift(sp.Outline.First(l => !l.Hole), built, slabOut: false)), ["name"] = sp.Space.DisplayName };
                if (sp.Space.RoomFunction is { Length: > 0 } f2) drawn["function"] = f2;
                var id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", drawn));
                Count("rooms");
                return id;
            }
        }

        /// <summary>
        /// A loop (its region on its left) with each edge moved off its line by the element built on it: out to the wall's core
        /// exterior face (<paramref name="slabOut"/>, a floor under the shell), or in to the face toward the region (a room drawn,
        /// an outdoor space, a void); an edge with no wall stays on the line.
        /// </summary>
        List<Vec2> Shift(Loop loop, List<(Run Run, string Id)> built, bool slabOut)
        {
            var pts = loop.Points;
            var n = pts.Count;
            var shifted = new (Vec2 A, Vec2 B)[n];
            for (var i = 0; i < n; i++)
            {
                var (a, b) = (pts[i], pts[(i + 1) % n]);
                var (va, vb) = (V(a), V(b));
                var dir = (vb - va).Normalized();
                var right = new Vec2(dir.Y, -dir.X);
                var d = 0.0;
                if (WallOn(a, b, built) is { } wall)
                {
                    // The wall's own way: its left and right faces (from its layers), as the loop's right or left side.
                    var (ws, we) = (Walls.Start(wall), Walls.End(wall));
                    var same = Vec2.Dot(we - ws, vb - va) > 0;
                    var (left, rightFace) = Faces(wall, slabOut);
                    // slabOut: outward, the loop's right; else inward, its left (negative along `right`).
                    d = slabOut ? (same ? rightFace : left) : -(same ? left : rightFace);
                }
                shifted[i] = (va + right * d, vb + right * d);
            }
            var o = new List<Vec2>(n);
            for (var i = 0; i < n; i++)
            {
                var (p, q) = (shifted[(i + n - 1) % n], shifted[i]);
                // Consecutive edges of a layout's loop are square to each other: the corner takes x from the upright one, y from the other.
                var prevVertical = Math.Abs(p.A.X - p.B.X) < 1e-9;
                o.Add(prevVertical ? new Vec2(p.A.X, q.A.Y) : new Vec2(q.A.X, p.A.Y));
            }
            return o;
        }

        /// <summary>The wall built on the line of a loop's edge that covers most of it; null when none (an open or glazed side).</summary>
        Entity? WallOn(Pt a, Pt b, List<(Run Run, string Id)> built)
        {
            var vertical = a.X == b.X;
            var c = vertical ? a.X : a.Y;
            var (lo, hi) = vertical ? (Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)) : (Math.Min(a.X, b.X), Math.Max(a.X, b.X));
            var best = built.Where(x => x.Run.Vertical == vertical && x.Run.C == c && SegmentRoles.IsWall(x.Run.Role))
                .Select(x => (x.Id, Overlap: Math.Min(hi, x.Run.To) - Math.Max(lo, x.Run.From))).Where(x => x.Overlap > 0).OrderByDescending(x => x.Overlap).FirstOrDefault();
            return best.Id == null ? null : ctx.Model.Get(best.Id);
        }

        /// <summary>How far a wall's left and right faces lie from its axis (m, positive); with <paramref name="core"/> its core's faces.</summary>
        (double Left, double Right) Faces(Entity wall, bool core)
        {
            var bands = Walls.Section(ctx.Model, wall);
            if (bands.Count == 0)
            {
                var t = wall.Num("thickness", 0.2) / 2;
                return (t, t);
            }
            var use = core && bands.Any(b => b.Core) ? bands.Where(b => b.Core).ToList() : bands.ToList();
            return (use.Max(b => b.To), -use.Min(b => b.From));
        }

        // ─── Types and storeys ───────────────────────────────────────────

        Dictionary<string, string> Types()
        {
            var o = new Dictionary<string, string>();
            var given = rules["types"] as JsonObject;
            foreach (var role in new[] { SegmentRoles.Shell, SegmentRoles.Structural, SegmentRoles.Partition })
            {
                var spec = given?[role];
                var t = Json.Number(spec) ?? (spec is JsonObject so ? Json.Number(so["thickness"]) : null);
                if (spec is JsonValue v && v.TryGetValue<string>(out var named))
                {
                    o[role] = (ctx.Model.Get(named) is { Class: IfcClass.WallType } byId ? byId : ctx.Model.OfClass(IfcClass.WallType).FirstOrDefault(x => x.Name == named))?.Id
                        ?? throw new CommandException($"There is no wall type „{named}” for the {role} walls.");
                    continue;
                }
                if (spec is JsonObject { } obj && obj["layers"] is JsonArray)
                {
                    var tn = (string?)obj["name"] ?? $"Layout {role}";
                    o[role] = ctx.Model.OfClass(IfcClass.WallType).FirstOrDefault(x => x.Name == tn)?.Id
                        ?? (string)Cmd("architecture.createWallType", new JsonObject { ["name"] = tn, ["layers"] = obj["layers"]!.DeepClone() })!["id"]!;
                    continue;
                }
                var thickness = t ?? DefaultThickness[role];
                if (!(thickness > 0.01 && thickness < 3)) throw new CommandException($"The {role} walls' thickness must be a length in metres (0.30), not {thickness}.");
                var name = (spec as JsonObject)?["name"] is JsonValue nv && nv.TryGetValue<string>(out var nn) ? nn : $"{RoleName(role)} {thickness * 1000:0}";
                var material = (spec as JsonObject)?["material"] is JsonValue mv && mv.TryGetValue<string>(out var mm) ? mm : role == SegmentRoles.Partition ? "Masonry partition" : "Masonry";
                o[role] = ctx.Model.OfClass(IfcClass.WallType).FirstOrDefault(x => x.Name == name)?.Id
                    ?? (string)Cmd("architecture.createWallType", new JsonObject
                    {
                        ["name"] = name,
                        ["layers"] = new JsonArray(new JsonObject { ["material"] = material, ["thickness"] = thickness, ["core"] = true }),
                    })!["id"]!;
            }
            return o;
        }

        static string RoleName(string role) => role switch
        {
            SegmentRoles.Shell => "Exterior wall",
            SegmentRoles.Structural => "Structural wall",
            _ => "Partition",
        };

        string SlabType()
        {
            var spec = rules["slab"];
            if (spec is JsonValue v && v.TryGetValue<string>(out var named))
                return (ctx.Model.Get(named) is { Class: IfcClass.SlabType } byId ? byId : ctx.Model.OfClass(IfcClass.SlabType).FirstOrDefault(x => x.Name == named))?.Id
                    ?? throw new CommandException($"There is no floor type „{named}”.");
            var t = Json.Number(spec) ?? (spec is JsonObject so ? Json.Number(so["thickness"]) : null) ?? DefaultSlab;
            if (!(t > 0.01 && t < 3)) throw new CommandException($"The floor's thickness must be a length in metres (0.20), not {t}.");
            var name = $"Floor {t * 1000:0}";
            return ctx.Model.OfClass(IfcClass.SlabType).FirstOrDefault(x => x.Name == name)?.Id
                ?? (string)Cmd("architecture.createSlabType", new JsonObject
                {
                    ["name"] = name, ["layers"] = new JsonArray(new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = t, ["core"] = true }),
                })!["id"]!;
        }

        /// <summary>
        /// Each layout storey's storey in the model: the one the rules name (<c>storeys: {P: name or id}</c>), else the one of its
        /// name, else the model's storey in the same place (from the ground floor up, the foundations left out) when no other layout storey took it by name, else a new
        /// one on top (<c>heights: {E: 2.8}</c> or <c>height</c>, 3 m by default).
        /// </summary>
        Dictionary<string, string> Storeys()
        {
            var o = new Dictionary<string, string>();
            var map = rules["storeys"] as JsonObject;
            // Placed by order from the ground floor up: the storeys at or above ±0.00 (never the foundations), else all.
            List<Entity> Above() => Spatial.Storeys(ctx.Model).Where(x => x.Num("elevation") >= -1e-6).ToList() is { Count: > 0 } up ? up : Spatial.Storeys(ctx.Model).ToList();
            var model = Above();
            Entity? Named(string n) => ctx.Model.Get(n) is { Class: IfcClass.BuildingStorey } s ? s : Spatial.Storeys(ctx.Model).FirstOrDefault(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase));
            foreach (var s in plan.Storeys)
            {
                if ((string?)map?[s.Name] is { } given)
                    o[s.Name] = (Named(given) ?? throw new CommandException($"There is no storey „{given}” for {s.Name}.")).Id;
                else if (Named(s.Name) is { } same) o[s.Name] = same.Id;
            }
            for (var i = 0; i < plan.Storeys.Count; i++)
            {
                var s = plan.Storeys[i];
                if (o.ContainsKey(s.Name)) continue;
                if (i < model.Count && !o.ContainsValue(model[i].Id) && plan.Storeys.All(x => !string.Equals(x.Name, model[i].Name, StringComparison.OrdinalIgnoreCase)))
                {
                    o[s.Name] = model[i].Id;
                    continue;
                }
                var h = Json.Number((rules["heights"] as JsonObject)?[s.Name]) ?? Json.Number(rules["height"]) ?? 3.0;
                o[s.Name] = (string)Cmd("storey.create", new JsonObject { ["name"] = s.Name, ["height"] = h })!["id"]!;
                model = Above();
                Count("storeys");
            }
            // A height asked for a storey the layout uses is set on it.
            foreach (var s in plan.Storeys)
                if ((Json.Number((rules["heights"] as JsonObject)?[s.Name]) ?? Json.Number(rules["height"])) is { } h && ctx.Model.Get(o[s.Name]) is { } st && Math.Abs(st.Num("height", 3) - h) > 1e-9)
                    Cmd("storey.update", new JsonObject { ["id"] = st.Id, ["height"] = h });
            return o;
        }

        // ─── Doors and windows by the rules ──────────────────────────────

        /// <summary>
        /// The rules' doors and windows of each room (<c>openings: {"living": [...], "E/bed1": [...]}</c>), each item as the room
        /// configurator takes it (kind, type, sill, key, offset) and placed by <c>toward</c> (a space it shares a side with, or
        /// <c>outside</c>) or <c>facade</c> (N, S, E or W): at the middle of the longest such piece, moved <c>offset</c> along it.
        /// </summary>
        void Openings(StoreyPlan s, string storeyId, JsonObject rooms, List<(Run Run, string Id)> built)
        {
            if (rules["openings"] is not JsonObject all) return;
            foreach (var sp in s.Spaces.Where(x => SpaceKinds.Inside(x.Space.Kind)))
            {
                var items = all[$"{s.Name}/{sp.Space.Id}"] as JsonArray ?? all[sp.Space.Id] as JsonArray;
                if (items == null || items.Count == 0) continue;
                var roomId = (string)rooms[$"{s.Name}/{sp.Space.Id}"]!;
                var list = new JsonArray();
                var n = 0;
                foreach (var node in items)
                {
                    if (node is not JsonObject item) continue;
                    var piece = PieceFor(s, sp, item) ?? throw new CommandException($"„{sp.Space.Id}” on {s.Name}: no side {((string?)item["toward"] is { } t ? $"toward {t}" : $"on the {(string?)item["facade"]} façade")} for its {(string?)item["kind"] ?? "door"}.");
                    var (a, b) = (V(piece.Vertical ? new Pt(piece.C, piece.From) : new Pt(piece.From, piece.C)), V(piece.Vertical ? new Pt(piece.C, piece.To) : new Pt(piece.To, piece.C)));
                    var at = (a + b) * 0.5 + (b - a).Normalized() * (Json.Number(item["offset"]) ?? 0);
                    var entry = new JsonObject
                    {
                        ["key"] = (string?)item["key"] ?? $"{(string?)item["kind"] ?? "door"}{++n}",
                        ["kind"] = (string?)item["kind"] ?? "door",
                        ["at"] = new JsonArray(at.X, at.Y),
                    };
                    foreach (var k in new[] { "type", "typeId", "sill" }) if (item[k] is { } v) entry[k] = v.DeepClone();
                    list.Add((JsonNode)entry);
                }
                Cmd("architecture.setRoomOpenings", new JsonObject { ["id"] = roomId, ["on"] = true, ["items"] = list });
                Count("openingRules");
            }
        }

        Piece? PieceFor(StoreyPlan s, SpacePlan sp, JsonObject item)
        {
            var k = sp.Index;
            var mine = s.Pieces.Where(p => p.Low == k || p.High == k).ToList();
            if ((string?)item["toward"] is { } toward)
            {
                var other = toward == LayoutText.Outside ? -1 : plan.Layout.Programme.Select((p, i) => (p.Id, i)).Where(x => x.Id == toward).Select(x => x.i).DefaultIfEmpty(-2).First();
                return mine.Where(p => (p.Low == k ? p.High : p.Low) == other).MaxBy(p => p.To - p.From);
            }
            if (((string?)item["facade"])?.ToUpperInvariant() is { } f && Facades.Contains(f))
                return mine.Where(p => p.Role == SegmentRoles.Shell && (f switch
                {
                    "N" => !p.Vertical && p.Low == k,
                    "S" => !p.Vertical && p.High == k,
                    "E" => p.Vertical && p.Low == k,
                    _ => p.Vertical && p.High == k,
                })).MaxBy(p => p.To - p.From);
            throw new CommandException($"„{sp.Space.Id}”'s {(string?)item["kind"] ?? "door"}: say toward which space it goes (toward) or on which façade (facade: N, S, E or W).");
        }
    }
}
