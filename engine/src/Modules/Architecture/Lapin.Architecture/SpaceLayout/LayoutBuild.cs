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
public static partial class LayoutBuild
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
        if (plan.Storeys.Count == 0 && a["rules"]?["raw"] is not JsonObject { Count: > 0 }) throw new CommandException("The layout has no storey.");
        var name = ((string?)a["name"] ?? (string?)rules["name"] ?? plan.Layout.Title)?.Trim() is { Length: > 0 } n ? n : "layout";
        // The styles the rules and the programme name (stage 5 of the shell): their rules under the build's own.
        rules = LayoutStyles.Resolve(ctx.Model, rules, plan.Layout);
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Layouts are built in a session.");
        return new Builder(ctx, catalog, plan, rules, name).Run();
    }

    /// <summary>A command's context that gives the next new id asked for from a reserved one: the old element's GlobalId.</summary>
    sealed class KeyedContext(ICommandContext inner) : ICommandContext
    {
        string? _reserved;
        public void Reserve(string? id) => _reserved = id;
        public IModelView Model => inner.Model;
        public string Author => inner.Author;
        public IReadOnlyList<Change<Entity>> EntityChanges => inner.EntityChanges;
        public IReadOnlyList<Change<Relation>> RelationChanges => inner.RelationChanges;
        public IReadOnlyList<Change<Entity>> CommandChanges => inner.CommandChanges;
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

    sealed partial class Builder(ICommandContext ctx, ModuleCatalog catalog, LayoutPlan plan, JsonObject rules, string layoutName)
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
            // An element changed by hand that its owner keeps (rules.keep: the shell's Keep mine): it stays as it is, for its key.
            if (_old.TryGetValue(key, out var mine) && _keep.Contains(mine.Id) && ctx.Model.Get(mine.Id) != null) { _taken.Add(mine.Id); _kept++; return mine.Id; }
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

        /// <summary>The shell walls' type this build makes them of.</summary>
        string _shellType = "";

        /// <summary>The keys this build makes: an old id of one of them is kept for it, never given to another element.</summary>
        readonly HashSet<string> Wanted = new(StringComparer.Ordinal);

        /// <summary>Elements the last build made, changed by hand since, kept as they are (rules.keep).</summary>
        readonly HashSet<string> _keep = new((rules["keep"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>(), StringComparer.Ordinal);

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
            // Before they go: the rooms' doors and windows as they stand (moved, turned or retyped by hand), and the openings placed
            // by hand in the walls and floors it made, taken off their hosts to be put back in the same hosts rebuilt.
            CaptureOpenings(olds);
            CaptureOutdoor(olds);
            DetachHandPlaced(olds);
            foreach (var id in _keep) _taken.Add(id);
            foreach (var e in olds.OrderBy(e => e.Class == IfcClass.Wall ? 2 : e.Class == IfcClass.Slab ? 1 : 0))
                if (!_keep.Contains(e.Id) && ctx.Model.Get(e.Id) != null) ctx.Remove(e.Id);
            foreach (var s in plan.Storeys)
            {
                foreach (var r in s.Runs) Wanted.Add(r.Key);
                foreach (var sp in s.Spaces) Wanted.Add($"{s.Name}|space|{sp.Space.Id}");
            }

            foreach (var (_, st) in rules["raw"] as JsonObject ?? [])
                foreach (var list in new[] { "walls", "rooms" })
                    foreach (var item in st?[list] as JsonArray ?? []) if ((string?)item?["key"] is { } rk) Wanted.Add(rk);
            var types = Types();
            _shellType = types[SegmentRoles.Shell];
            var slabType = SlabType();
            _floorType = slabType;
            var storeys = Storeys();
            _storeys = storeys;
            // Shaped storeys (polygon blocks) are built as storeys given as they are (rules.raw), by Raw below.
            ShapedStoreys(storeys);
            var rooms = new JsonObject();
            var areas = new JsonArray();
            StoreyPlan? below = null;
            for (var si = 0; si < plan.Storeys.Count; si++)
            {
                var s = plan.Storeys[si];
                if (s.Shape != null) { below = s; continue; }
                var storey = ctx.Model.Get(storeys[s.Name])!;
                var height = storey.Num("height", 3);
                var built = new List<(Run Run, string Id)>();
                foreach (var run in s.Runs)
                {
                    var (p1, p2) = (V(run.A), V(run.B));
                    switch (run.Role)
                    {
                        case SegmentRoles.Shell when GlazedVoidStretches(s, run) is { } stretches:
                            foreach (var (part, glazed) in stretches)
                            {
                                var (q1, q2) = (V(part.A), V(part.B));
                                Wanted.Add(part.Key);
                                if (glazed)
                                {
                                    built.Add((part, Make(part.Key, "IfcCurtainWall", () => Cmd("architecture.addCurtainWall", new JsonObject
                                    {
                                        ["storeyId"] = storey.Id, ["x1"] = q1.X, ["y1"] = q1.Y, ["x2"] = q2.X, ["y2"] = q2.Y, ["height"] = height,
                                    }))));
                                    Count("curtainWalls");
                                    continue;
                                }
                                var piece = Make(part.Key, IfcClass.Wall, () => Cmd("architecture.addWall", new JsonObject
                                {
                                    ["storeyId"] = storey.Id, ["typeId"] = types[run.Role], ["x1"] = q1.X, ["y1"] = q1.Y, ["x2"] = q2.X, ["y2"] = q2.Y, ["height"] = height,
                                    [StructuralUsage.Key] = true,
                                }));
                                built.Add((part, piece));
                                Reattach(part.Key, piece);
                                Count("walls");
                            }
                            break;
                        case SegmentRoles.Shell or SegmentRoles.Structural or SegmentRoles.Partition:
                        {
                            var args = new JsonObject
                            {
                                ["storeyId"] = storey.Id, ["typeId"] = types[run.Role], ["x1"] = p1.X, ["y1"] = p1.Y, ["x2"] = p2.X, ["y2"] = p2.Y, ["height"] = height,
                            };
                            if (run.Role != SegmentRoles.Partition) args[StructuralUsage.Key] = true;
                            var wall = Make(run.Key, IfcClass.Wall, () => Cmd("architecture.addWall", args));
                            built.Add((run, wall));
                            Reattach(run.Key, wall);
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
                            Make(run.Key, Railings.Class, () => Railing(storey.Id, p1, p2));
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
                    var slab = Make(key, IfcClass.Slab, () => Cmd("architecture.addSlab", args));
                    slabs.Add(slab);
                    Reattach(key, slab);
                    Count("slabs");
                }
                if (slabs.Count > 0)
                    foreach (var sp in s.Spaces.Where(x => x.Space.Kind == SpaceKinds.Stair && HasSpace(Beside(s.Name, -1), x.Space.Id)))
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

                // Double heights (a shell's voids, stage 7): an opening in this storey's floor over each, keyed by the storey.
                var nv = 0;
                foreach (var loop in (rules["voids"]?[s.Name] as JsonArray ?? []).OfType<JsonArray>())
                {
                    var pts = loop.Select(Args.PointOf).ToList();
                    var mid = new Vec2(pts.Average(p => p.X), pts.Average(p => p.Y));
                    var slab = slabs.FirstOrDefault(id => Polygon2.Contains(Slabs.Contour(ctx.Model.Get(id)!), mid));
                    if (slab == null) { _warnings.Add($"A double height on {s.Name} is over no floor: no void made."); continue; }
                    var key = $"{s.Name}|void|{nv++}";
                    Wanted.Add(key);
                    Make(key, IfcClass.OpeningElement, () => Cmd("architecture.addSlabOpening", new JsonObject { ["slabId"] = slab, ["points"] = Points(pts) }));
                    Count("voids");
                }

                // The rooms, found in their walls; the outdoor spaces, drawn, with their own floors and edges (stage 5).
                foreach (var sp in s.Spaces)
                {
                    var key = $"{s.Name}|space|{sp.Space.Id}";
                    string id;
                    if (SpaceKinds.Inside(sp.Space.Kind)) { id = Room(storey.Id, sp, key, built, s.Name); MarkClearHeights(s.Name, id); }
                    else
                    {
                        var outline = sp.Outline.First(l => !l.Hole);
                        id = Make(key, Rooms.Class, () => Cmd("architecture.addRoom", new JsonObject
                        {
                            ["storeyId"] = storey.Id, ["points"] = Points(Shift(outline, built, slabOut: false)),
                            ["name"] = sp.Space.DisplayName, ["function"] = sp.Space.RoomFunction,
                        }));
                        Outdoor(si, s, sp.Space.Id, sp.Space.Function ?? "terrace", outline, id, key, storey, built);
                        Count("outdoor");
                    }
                    rooms[$"{s.Name}/{sp.Space.Id}"] = id;
                    var measured = Rooms.Live(ctx.Model.Get(id)!, ctx.Model, ctx.Services) ?? Rooms.Stored(ctx.Model.Get(id)!);
                    areas.Add((JsonNode)new JsonObject
                    {
                        ["storey"] = s.Name, ["space"] = sp.Space.Id, ["id"] = id, ["name"] = sp.Space.DisplayName, ["kind"] = sp.Space.Kind,
                        ["target"] = sp.Space.Target, ["axes"] = Math.Round(sp.Area, 3), ["net"] = measured == null ? null : Math.Round(NetOf(ctx.Model.Get(id)!, measured), 3),
                    });
                }
                // The storey below's roof this one leaves uncovered: proposed, built as terraces when the rules accept them.
                Terraces(si, s, storey, built, rooms, areas);
                RoomOpeningRules(si, s, rooms, built);
                Stair(si, s, storey, built);
                below = s;
                _built[s.Name] = built;
            }
            Raw(types, slabType, rooms, areas);
            Roof();
            DropDetached();
            DropOrphanOutdoorParts();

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
                ["glazing"] = _glazing,
                ["stairs"] = _stairs,
                ["roofs"] = _roofs,
                ["terraces"] = _terraces,
                ["replaced"] = olds.Count,
                ["keptIds"] = _kept,
                ["keptOpenings"] = _keptOpenings,
                ["warnings"] = warnings,
            };
        }

        /// <summary>Where the layout's grid lies in the project (<c>frame:</c>): every point the build makes is placed by it.</summary>
        readonly LayoutFrames.Placed _frame = LayoutFrames.Resolve(plan.Layout.Frame, ctx.Model);

        /// <summary>A point of the layout (mm, in its grid) in the project's plan (m).</summary>
        Vec2 V(Pt p) => _frame.Place(Mm.M(p.X), Mm.M(p.Y));

        /// <summary>
        /// A shell run in front of a double height (a shell's void, <c>rules.voids</c>, or a space of the function Void) split where it is, when the rules
        /// glaze them (<c>doubleHeights: {facade: "glazed"}</c>, decision 3812): its stretches along it, those of the void as curtain
        /// walls (role glazed), the rest walls; the first wall keeps the run's key, the others and the glass keyed after it. Null:
        /// built whole, as before.
        /// </summary>
        List<(Run Part, bool Glazed)>? GlazedVoidStretches(StoreyPlan s, Run run)
        {
            if ((string?)(rules["doubleHeights"] as JsonObject)?["facade"] != "glazed") return null;
            var loops = (rules["voids"]?[s.Name] as JsonArray ?? []).OfType<JsonArray>().Select(l => l.Select(Args.PointOf).ToList()).ToList();
            var voids = s.Spaces.Where(sp => string.Equals(sp.Space.Function, "Void", StringComparison.OrdinalIgnoreCase) || loops.Any(l => Polygon2.Contains(l, V(sp.Seed))))
                .Select(sp => sp.Index).ToHashSet();
            bool Void(int i) => voids.Contains(i);
            if (!run.Pieces.Any(p => Void(p.Low) || Void(p.High))) return null;
            // Along the run from A: each piece's span, glazed or not, merged while alike.
            var forward = run.Vertical ? run.B.Y > run.A.Y : run.B.X > run.A.X;
            var spans = run.Pieces.Select(p => (From: p.From, To: p.To, Glazed: Void(p.Low) || Void(p.High)))
                .OrderBy(x => forward ? x.From : -x.To).ToList();
            var merged = new List<(long From, long To, bool Glazed)>();
            foreach (var x in spans)
                if (merged.Count > 0 && merged[^1].Glazed == x.Glazed) merged[^1] = (Math.Min(merged[^1].From, x.From), Math.Max(merged[^1].To, x.To), x.Glazed);
                else merged.Add(x);
            Pt P(long t) => run.Vertical ? new Pt(run.C, t) : new Pt(t, run.C);
            var o = new List<(Run, bool)>();
            var (nw, ng) = (0, 0);
            foreach (var m in merged)
            {
                var (a, b) = forward ? (P(m.From), P(m.To)) : (P(m.To), P(m.From));
                var key = m.Glazed ? $"{run.Key}|glazed#{ng++}" : nw++ == 0 ? run.Key : $"{run.Key}#{nw}";
                var pieces = run.Pieces.Where(p => p.From >= m.From && p.To <= m.To).ToList();
                o.Add((run with { From = m.From, To = m.To, A = a, B = b, Pieces = pieces, Key = key, Role = m.Glazed ? SegmentRoles.Glazed : run.Role }, m.Glazed));
            }
            return o;
        }

        /// <summary>
        /// A railing on a railing run (round a double height, between two spaces): in the rules' look (<c>rules.railing</c>: its style,
        /// height and sizes, decision 3812), else as the tool makes one.
        /// </summary>
        JsonObject? Railing(string storeyId, Vec2 p1, Vec2 p2) => Railing(storeyId, [p1, p2]);

        /// <summary>A railing along a polyline (an arc's chords, by the one rule).</summary>
        JsonObject? Railing(string storeyId, IReadOnlyList<Vec2> pts)
        {
            var look = rules["railing"] as JsonObject;
            var args = new JsonObject { ["storeyId"] = storeyId, ["points"] = new JsonArray([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]) };
            if ((string?)look?["style"] is { } style) args["style"] = style;
            if (Json.Number(look?["height"]) is { } h) args["height"] = h;
            var made = Cmd("architecture.addRailing", args);
            if (look != null && (string?)made?["id"] is { } id) OutdoorSpaces.Dress(ctx, id, look);
            return made;
        }

        /// <summary>A room under a sloped top (a shell's attic, decision 3755): the top it is measured under, so its net area counts as the rule says.</summary>
        void MarkClearHeights(string label, string roomId)
        {
            if (rules[ClearHeights.Key]?[label] is not JsonObject top || ctx.Model.Get(roomId) is not { } room) return;
            var attrs = room.CloneAttrs();
            attrs[ClearHeights.Key] = top.DeepClone();
            ctx.Replace(room.With(attrs: attrs));
        }

        /// <summary>A room's net floor area as the build reports it: what its stamp, schedule and IFC quantities read.</summary>
        double NetOf(Entity room, Rooms.Outline o) => Rooms.MeasuresOf(room, o, ctx.Model).NetArea;
        static JsonArray Points(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);
        static JsonObject Divider(string storeyId, Vec2 a, Vec2 b) => new() { ["storeyId"] = storeyId, ["kind"] = "line", ["points"] = new JsonArray(new JsonArray(a.X, a.Y), new JsonArray(b.X, b.Y)) };
        /// <summary>A room separation line along a polyline (an arc's chords).</summary>
        static JsonObject Divider(string storeyId, IReadOnlyList<Vec2> pts) => pts.Count == 2 ? Divider(storeyId, pts[0], pts[1])
            : new() { ["storeyId"] = storeyId, ["kind"] = "polyline", ["points"] = new JsonArray([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]) };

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
        /// an outdoor space, a void; with <paramref name="core"/>, to its core's face: an outdoor space's floor against the shell);
        /// an edge with no wall stays on the line.
        /// </summary>
        List<Vec2> Shift(Loop loop, List<(Run Run, string Id)> built, bool slabOut, bool core = false)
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
                    var (left, rightFace) = Faces(wall, slabOut || core);
                    // slabOut: outward, the loop's right; else inward, its left (negative along `right`).
                    d = slabOut ? (same ? rightFace : left) : -(same ? left : rightFace);
                }
                shifted[i] = (va + right * d, vb + right * d);
            }
            var o = new List<Vec2>(n);
            for (var i = 0; i < n; i++)
            {
                var (p, q) = (shifted[(i + n - 1) % n], shifted[i]);
                // The corner where the two moved edges' lines meet (square in the grid, at any angle in the plan once turned).
                o.Add(Meet(p.A, p.B, q.A, q.B) ?? q.A);
            }
            return o;
        }

        /// <summary>Where the lines through a â†’ b and c â†’ d meet; null when they run side by side.</summary>
        internal static Vec2? Meet(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            var (r, s) = (b - a, d - c);
            var den = Vec2.Cross(r, s);
            if (Math.Abs(den) < 1e-12 * Math.Max(1, r.Length * s.Length)) return null;
            return a + r * (Vec2.Cross(c - a, s) / den);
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
            Entity? Named(string n) => ctx.Model.Get(n) is { Class: IfcClass.BuildingStorey } s ? s : Spatial.Storeys(ctx.Model).FirstOrDefault(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase));
            // The project's storeys from the lowest up.
            List<Entity> All() => [.. Spatial.Storeys(ctx.Model).OrderBy(x => x.Num("elevation"))];
            // Anchors: a storey given in rules.storeys, else one named as a project storey.
            foreach (var s in plan.Storeys)
            {
                if ((string?)map?[s.Name] is { } given)
                    o[s.Name] = (Named(given) ?? throw new CommandException($"There is no storey „{given}” for {s.Name}.")).Id;
                else if (Named(s.Name) is { } same) o[s.Name] = same.Id;
            }
            // The ground storey (ground: P1, else the first one when nothing is anchored) at the project's ±0.00: the lowest at or above it.
            var groundName = plan.Layout.Ground ?? (o.Count == 0 && plan.Storeys.Count > 0 ? plan.Storeys[0].Name : null);
            if (groundName != null && plan.Storeys.FirstOrDefault(x => string.Equals(x.Name, groundName, StringComparison.OrdinalIgnoreCase)) is { } g && !o.ContainsKey(g.Name))
                o[g.Name] = All().FirstOrDefault(x => x.Num("elevation") >= -1e-6 && !o.ContainsValue(x.Id)) is { } zero ? zero.Id : Make(g.Name, null);
            // The others by order from those placed: a storey written after one takes the next project storey above it, one written
            // before it the next one below (a basement under the ground floor), made when there is none.
            for (var changed = true; changed;)
            {
                changed = false;
                for (var i = 0; i < plan.Storeys.Count; i++)
                {
                    var s = plan.Storeys[i];
                    if (o.ContainsKey(s.Name)) continue;
                    var all = All();
                    if (i > 0 && o.TryGetValue(plan.Storeys[i - 1].Name, out var under))
                    {
                        var at = all.FindIndex(x => x.Id == under);
                        o[s.Name] = all.Skip(at + 1).FirstOrDefault(x => !o.ContainsValue(x.Id)) is { } up ? up.Id : Make(s.Name, null);
                        changed = true;
                    }
                    else if (i + 1 < plan.Storeys.Count && o.TryGetValue(plan.Storeys[i + 1].Name, out var over))
                    {
                        var at = all.FindIndex(x => x.Id == over);
                        if (all.Take(Math.Max(at, 0)).LastOrDefault(x => !o.ContainsValue(x.Id)) is { } down) o[s.Name] = down.Id;
                        else
                        {
                            var h = Height(s.Name) ?? 3.0;
                            o[s.Name] = Make(s.Name, (ctx.Model.Get(over)?.Num("elevation") ?? 0) - h);
                        }
                        changed = true;
                    }
                }
            }
            double? Height(string name) => Json.Number((rules["heights"] as JsonObject)?[name]) ?? Json.Number(rules["height"]);
            string Make(string name, double? elevation)
            {
                var a = new JsonObject { ["name"] = name, ["height"] = Height(name) ?? 3.0 };
                if (elevation is { } e) a["elevation"] = e;
                Count("storeys");
                return (string)Cmd("storey.create", a)!["id"]!;
            }
            // A height asked for a storey the layout uses is set on it.
            foreach (var s in plan.Storeys)
                if ((Json.Number((rules["heights"] as JsonObject)?[s.Name]) ?? Json.Number(rules["height"])) is { } h && ctx.Model.Get(o[s.Name]) is { } st && Math.Abs(st.Num("height", 3) - h) > 1e-9)
                    Cmd("storey.update", new JsonObject { ["id"] = st.Id, ["height"] = h });
            return o;
        }
    }
}
