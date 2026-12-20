using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// A layout's doors and windows (docs/plan-space-layout.md §1.5, decision 3585; stage 5), written through the room configurator
/// (<c>architecture.setRoomOpenings</c>) so it shows them and the user edits them there:
/// <list type="bullet">
/// <item>per function, defaults in code: a bedroom (an office, a dining room) a door toward the hall and windows on its shell sides
/// with a glazed area of at least <see cref="DefaultGlazing"/> of its net floor (indicative); a living room windows on its façades
/// and a door toward the hall or the kitchen (none where it is open to them); a kitchen likewise; a bathroom or a WC a door toward
/// the hall and a small window only when it has a shell side (an inner one none); a store, a technical room a door; the hall of
/// the lowest storey the entrance door on its shell side toward the street (<c>rules.entrance</c>);</item>
/// <item>overridden in <c>rules.openings</c> by the room's id (<c>"E/bed1"</c> or <c>"bed1"</c>) or its function (<c>"bedroom"</c>):
/// a list of items (<c>kind</c>, <c>type</c> by name or id, <c>toward</c> a space or <c>outside</c> or a list of them, or <c>facade</c>
/// N/S/E/W/any, <c>offset</c> from the side's middle or from its <c>from: start|end</c>, <c>count</c>, <c>glazing</c>, <c>sill</c>, <c>key</c>);</item>
/// <item>built again, each door and window keeps its GlobalId (keyed by its room and its entry), a door moved, turned, retyped or
/// raised by hand keeps what was done to it, an entry the user added in the configurator stays, and a door or opening placed by hand
/// with the ordinary tools in a wall or floor the layout made is put back in the same element rebuilt (or removed, said, when the
/// element is gone or it no longer fits).</item>
/// </list>
/// </summary>
public static partial class LayoutBuild
{
    /// <summary>The glazed share of a habitable room's net floor the defaults give it (1/8, indicative: the user's norm decides).</summary>
    public const double DefaultGlazing = 0.125;
    /// <summary>On a room: the keys of its configurator entries the layout's rules made (the others are the user's own and stay).</summary>
    public const string RuleKeysKey = "spaceLayoutOpenings";

    public const string DoorTypeName = "Door 900×2100", NarrowDoorTypeName = "Door 800×2100", EntranceTypeName = "Entrance door 1000×2100",
        WindowTypeName = "Window 1200×1500", SmallWindowTypeName = "Window 600×600";

    static readonly string[] Habitable = ["bedroom", "living", "dining", "office", "kitchen"];
    static readonly string[] Wet = ["bath", "wc", "shower", "bathroom", "toilet"];
    static readonly string[] Service = ["storage", "technical", "garage"];

    /// <summary>
    /// An element made in this build given an old GlobalId (a door or window made by the room configurator, a part made by a
    /// command that makes several): the same entity under <paramref name="to"/>, its relationships following; false when that id
    /// is taken. A name given (a door's mark) is put back when no other element of its class has it.
    /// </summary>
    internal static bool RenameElement(ICommandContext ctx, string from, string to, string? name = null)
    {
        var m = ctx.Model;
        if (from == to || m.Get(from) is not { } e || m.Get(to) != null || m.GetRelation(to) != null) return false;
        var rels = m.RelationsOf(from).ToList();
        var keepName = name != null && !m.OfClass(e.Class).Any(x => x.Id != from && x.Name == name) ? name : e.Name;
        ctx.Add(new Entity(to, e.Class, keepName, e.CloneAttrs(), e.PredefinedType));
        foreach (var r in rels)
            ctx.ReplaceRelation(r with { Relating = r.Relating == from ? to : r.Relating, Related = [.. r.Related.Select(x => x == from ? to : x)] });
        ctx.Remove(from);
        return true;
    }

    sealed partial class Builder
    {
        /// <summary>A room's door or window as it stood before the build: its ids, and what was done to it by hand.</summary>
        sealed record OldOpening(string? FillId, string? OpeningId, string? Name, Vec2? Here, Vec2? Moved, JsonArray? Hand, JsonArray? Face, string? Type, double? Sill, JsonObject Item, bool Rule);

        /// <summary>A door, window or opening placed by hand in an element the layout made, off its host until the host is made again.</summary>
        sealed class Detached(string hostKey, string hostId, string opening, string? relation, Vec2? at, string name)
        {
            public string HostKey => hostKey;
            public string HostId => hostId;
            public string Opening => opening;
            public string? Relation => relation;
            public Vec2? At => at;
            public string Name => name;
            public bool Done;
        }

        readonly Dictionary<string, Dictionary<string, OldOpening>> _oldOpenings = new(StringComparer.Ordinal);
        readonly List<Detached> _detached = [];
        readonly JsonArray _glazing = [];
        int _keptOpenings;
        bool _entrance;
        string _floorType = "";
        Dictionary<string, string> _storeys = [];
        readonly Dictionary<string, List<(Run Run, string Id)>> _built = new(StringComparer.Ordinal);

        static string KeyOf(Entity e) => (string?)(e.Attrs[Key] as JsonObject)?["key"] ?? e.Id;
        static JsonArray J(Vec2 v) => new(Math.Round(v.X, 6), Math.Round(v.Y, 6));

        // ─── Before the old build goes ───────────────────────────────────

        /// <summary>The old rooms' configurator entries, each with its door or window as it stands now.</summary>
        void CaptureOpenings(List<Entity> olds)
        {
            var m = ctx.Model;
            foreach (var room in olds.Where(e => e.Class == Rooms.Class))
            {
                var ruleKeys = room.Attrs[RuleKeysKey] is JsonArray rk ? rk.Select(x => (string?)x).OfType<string>().ToHashSet() : [];
                var map = new Dictionary<string, OldOpening>(StringComparer.Ordinal);
                foreach (var node in (room.Attrs[RoomOpenings.Key] as JsonObject)?["items"] as JsonArray ?? [])
                {
                    if (node is not JsonObject it || (string?)it["key"] is not { } key) continue;
                    var fill = (string?)it["fill"] is { } fid && m.Get(fid) is { } f && f.Str(RoomOpenings.FillTag) == room.Id ? f : null;
                    Vec2? moved = null, standing = null;
                    JsonArray? hand = null, face = null;
                    string? type = null, opening = null;
                    double? sill = null;
                    if (fill != null && Openings.OpeningOf(m, fill.Id) is { } op && Openings.WallOf(m, op.Id) is { } wall && !PathCurve.Of(wall).IsArc)
                    {
                        opening = op.Id;
                        var place = Openings.Place(m, op);
                        var (ws, we) = (Walls.Start(wall), Walls.End(wall));
                        var d = (we - ws).Normalized();
                        var here = ws + d * place.Along;
                        standing = here;
                        // Moved by hand: no longer where its entry says along its wall (the entry's point is on the room's side, the
                        // door's on the wall's axis, so they are compared along the wall, as the configurator does).
                        if (it["at"] is JsonArray { Count: >= 2 } at && Math.Abs(Openings.AlongOf(wall, Args.PointOf(at)) - place.Along) > 1e-3) moved = here;
                        hand = J(fill.Bool("flipHand") ? -d : d);
                        face = J(fill.Bool("flipSide") ? -d.Perp : d.Perp);
                        if (m.RelatingOf(fill.Id, IfcClass.RelDefinesByType) is { } t && t.Id != (string?)it["type"]) type = t.Id;
                        var now = place.FillSill - place.SillBase;
                        var given = Json.Number(it["sill"]) ?? Openings.SpecOf(m, fill.Id)?.SillHeight;
                        if (given is not { } g || Math.Abs(g - now) > 1e-3) sill = now;
                    }
                    map[key] = new OldOpening(fill?.Id, opening, fill?.Name, standing, moved, hand, face, type, sill, (JsonObject)it.DeepClone(), ruleKeys.Contains(key));
                }
                if (map.Count > 0) _oldOpenings[KeyOf(room)] = map;
            }
        }

        /// <summary>
        /// The doors, windows and openings placed by hand (with the ordinary tools) in the walls and floors the layout made: taken off
        /// them, so they do not go with them, and kept to be put back when the same element (its key, so its GlobalId) is made again.
        /// </summary>
        void DetachHandPlaced(List<Entity> olds)
        {
            var m = ctx.Model;
            var oldRooms = olds.Where(e => e.Class == Rooms.Class).Select(e => e.Id).ToHashSet();
            foreach (var host in olds.Where(e => e.Class is IfcClass.Wall or IfcClass.Slab))
                foreach (var opening in m.RelatedOf(host.Id, IfcClass.RelVoidsElement).Where(o => o.Class == IfcClass.OpeningElement).ToList())
                {
                    // The layout's own (a stair's void), a stair element's, the rules' and the rooms' (made again from their entries).
                    if (opening.Attrs[Key] != null || opening.Str("stairId") != null) continue;
                    var fill = Openings.FillOf(m, opening.Id);
                    if (fill?.Attrs[Key] != null || (fill?.Str(RoomOpenings.FillTag) is { } room && oldRooms.Contains(room))) continue;
                    var rel = m.RelatedBy(opening.Id, IfcClass.RelVoidsElement).FirstOrDefault(r => r.Relating == host.Id);
                    if (rel == null) continue;
                    Vec2? at = null;
                    if (host.Class == IfcClass.Wall && !PathCurve.Of(host).IsArc)
                    {
                        var (a, b) = (Walls.Start(host), Walls.End(host));
                        at = a + (b - a).Normalized() * opening.Num("along");
                    }
                    var alone = rel.Related.Count == 1;
                    if (alone) ctx.RemoveRelation(rel.Id);
                    else ctx.ReplaceRelation(rel with { Related = [.. rel.Related.Where(x => x != opening.Id)] });
                    _detached.Add(new Detached(KeyOf(host), host.Id, opening.Id, alone ? rel.Id : null, at, fill?.Name ?? opening.Name));
                }
        }

        /// <summary>The hand-placed openings of the element of <paramref name="key"/> put back in it, made again as <paramref name="hostId"/>: at the same point in plan, when they still fit.</summary>
        void Reattach(string key, string hostId)
        {
            var m = ctx.Model;
            foreach (var d in _detached.Where(x => x.HostKey == key && !x.Done))
            {
                if (hostId != d.HostId || m.Get(d.Opening) is not { } opening) continue;
                d.Done = true;
                ctx.AddRelation(new Relation(d.Relation ?? ctx.NewId(), IfcClass.RelVoidsElement, hostId, [opening.Id]));
                var host = m.Get(hostId)!;
                if (host.Class != IfcClass.Wall) continue;
                try
                {
                    if (d.At is { } at && Openings.AlongKept(host, at) is { } along && Math.Abs(along - opening.Num("along")) > 1e-9)
                    {
                        var attrs = opening.CloneAttrs();
                        attrs["along"] = along;
                        ctx.Replace(opening = opening.With(attrs: attrs));
                    }
                    var p = Openings.Place(m, opening);
                    Openings.CheckFits(m, host, p.Along, p.Sill, p.Width, p.Height, opening.Id);
                }
                catch (CommandException ex)
                {
                    ctx.Remove(opening.Id);
                    _warnings.Add($"„{d.Name}”, placed by hand, no longer fits its wall rebuilt and was removed: {ex.Message}");
                }
            }
        }

        /// <summary>The hand-placed openings whose element the layout no longer makes: removed, and said.</summary>
        void DropDetached()
        {
            foreach (var d in _detached.Where(x => !x.Done))
            {
                d.Done = true;
                if (ctx.Model.Get(d.Opening) == null) continue;
                ctx.Remove(d.Opening);
                _warnings.Add($"„{d.Name}”, placed by hand, was in a wall or floor the layout no longer makes: removed.");
            }
        }

        // ─── The rules ───────────────────────────────────────────────────

        static string Fn(LayoutSpace s) => (s.Function ?? "").ToLowerInvariant();
        LayoutSpace Prog(int i) => plan.Layout.Programme[i];
        Vec2 Start(Piece p) => V(p.Vertical ? new Pt(p.C, p.From) : new Pt(p.From, p.C));
        Vec2 End(Piece p) => V(p.Vertical ? new Pt(p.C, p.To) : new Pt(p.To, p.C));
        static double Len(Piece p) => Mm.M(p.To - p.From);

        /// <summary>A door or window type by name or id, else the built-in one of that name made on first use.</summary>
        Entity JoineryType(JsonNode? given, string kind, string fallback)
        {
            var cls = kind == "door" ? IfcClass.DoorType : IfcClass.WindowType;
            if ((string?)given is { Length: > 0 } named)
                return Framed(ctx.Model.Get(named) is { Class: IfcClass.DoorType or IfcClass.WindowType } byId ? byId
                    : ctx.Model.OfClass(cls).FirstOrDefault(x => x.Name == named) ?? Builtin(named, kind)
                    ?? throw new CommandException($"There is no {kind} type „{named}”."));
            return Framed(ctx.Model.OfClass(cls).FirstOrDefault(x => x.Name == fallback) ?? Builtin(fallback, kind)!);
        }

        /// <summary>
        /// The frames' colour a style asks for (<c>rules.frame</c>, decision 3849: a card's field): a window or an outside door whose
        /// frames are another colour is built as a copy of its type in that colour (<c>Tall window 1000×2300 · #f4f1ea</c>, made once
        /// in the project); inside doors keep theirs. Without <c>frame</c> the types are as before.
        /// </summary>
        Entity Framed(Entity type)
        {
            if ((string?)rules["frame"] is not { Length: > 0 } colour || JoinerySpec.From(type.Attrs["spec"]) is not { } spec) return type;
            if (spec.IsDoor && !spec.IsExternal) return type;
            if (string.Equals(spec.Colors.Frame, colour, StringComparison.OrdinalIgnoreCase)) return type;
            var name = $"{type.Name} · {colour}";
            return ctx.Model.OfClass(type.Class).FirstOrDefault(x => x.Name == name)
                ?? Openings.CreateType(ctx, spec with { Name = name, Colors = spec.Colors with { Frame = colour, Leaf = spec.IsDoor ? spec.Colors.Leaf : colour } });
        }

        /// <summary>The built-in types the defaults use, made in the project the first time (their sizes are the usual ones, indicative).</summary>
        Entity? Builtin(string name, string kind)
        {
            JoinerySpec? spec = name switch
            {
                DoorTypeName => JoinerySpecs.Door,
                NarrowDoorTypeName => JoinerySpec.DefaultDoor(NarrowDoorTypeName) with { Width = 0.8 },
                EntranceTypeName => JoinerySpec.DefaultDoor(EntranceTypeName) with { Width = 1.0, IsExternal = true },
                WindowTypeName => JoinerySpecs.Window,
                SmallWindowTypeName => JoinerySpec.DefaultWindow(SmallWindowTypeName) with
                {
                    Width = 0.6, Height = 0.6, SillHeight = 1.5, Columns = [1], Rows = [1], Panels = [new(0, 0, "tilt-turn-left")],
                },
                // The built-in styles' own (decision 3812).
                _ => ModernStyle.JoineryType(name),
            };
            if (spec == null || spec.IsDoor != (kind == "door")) return null;
            return ctx.Model.OfClass(spec.IsDoor ? IfcClass.DoorType : IfcClass.WindowType).FirstOrDefault(x => x.Name == name) ?? Openings.CreateType(ctx, spec);
        }

        static JoinerySpec SpecOf(Entity type) => JoinerySpec.From(type.Attrs["spec"]) ?? throw new CommandException($"„{type.Name}” has no configuration.");

        /// <summary>
        /// A side of a room a door or window may go in, on a grid storey (a piece of the layout's grid) or a cut one (a shell's
        /// stretch, docs/plan-shell-volume.md stage 6): from <see cref="A"/> to <see cref="B"/>, its role, the space on its other side
        /// (a programme index, -1 outside), the façade a shell side faces (N, S, E, W), and the order its kind is listed in (the
        /// windows' ties broken the same on every build).
        /// </summary>
        sealed record Side(Vec2 A, Vec2 B, string Role, int Other, string? Facade, double Length, (double, double, double) Order);

        /// <summary>A grid storey's sides of a space: its pieces, in the storey's order.</summary>
        List<Side> Sides(StoreyPlan s, SpacePlan sp)
        {
            var k = sp.Index;
            return [.. s.Pieces.Where(p => p.Low == k || p.High == k).Select(p => new Side(Start(p), End(p), p.Role, p.Low == k ? p.High : p.Low,
                p.Role == SegmentRoles.Shell ? FacadeOf(sp, p) : null, Len(p), (p.Vertical ? 1 : 0, p.C, p.From)))];
        }

        /// <summary>An entry the configurator takes, and the side it lies on (to check it fits, and to keep a door moved by hand on it).</summary>
        sealed record Entry(JsonObject Item, Side? Side, Entity Type, bool Rule);

        /// <summary>
        /// Each room's doors and windows: its rules' (by id, else by function, else the defaults), what was done by hand to the doors
        /// made before put back, the entries the user added kept; set through the configurator, the ids kept, the glazing said.
        /// </summary>
        void RoomOpeningRules(int si, StoreyPlan s, JsonObject rooms, List<(Run Run, string Id)> built)
        {
            var walls = built.Where(x => SegmentRoles.IsWall(x.Run.Role)).Select(x => x.Id).ToList();
            foreach (var sp in s.Spaces.Where(x => x.Space.Kind == SpaceKinds.Room))
                RoomOpeningsOf(s.Name, sp.Space, sp.Area, (string)rooms[$"{s.Name}/{sp.Space.Id}"]!, Sides(s, sp), si == 0, walls);
        }

        /// <summary>
        /// One room's doors and windows (<paramref name="sides"/>: its sides; <paramref name="walls"/>: the walls built on its storey
        /// the entries are checked against), whether its storey is a grid's or a cut one.
        /// </summary>
        void RoomOpeningsOf(string storey, LayoutSpace space, double gross, string roomId, List<Side> sides, bool ground, IReadOnlyList<string> walls)
        {
            var all = rules["openings"];
            var off = all is JsonValue av && av.TryGetValue<bool>(out var ab) && !ab;
            var defaults = !off && !(rules["openingDefaults"] is JsonValue dv && dv.TryGetValue<bool>(out var db) && !db);
            var given = all as JsonObject;
            var m = ctx.Model;
            var roomKey = $"{storey}|space|{space.Id}";
            var room = m.Get(roomId)!;
            var net = Rooms.Live(room, m, ctx.Services)?.NetArea ?? gross;
            var stated = off ? null : given?[$"{storey}/{space.Id}"] as JsonArray ?? given?[space.Id] as JsonArray
                ?? (Fn(space) is { Length: > 0 } fn ? given?.FirstOrDefault(kv => string.Equals(kv.Key, fn, StringComparison.OrdinalIgnoreCase)).Value as JsonArray : null);
            var entries = stated != null ? Stated(storey, space, sides, stated, net, ground) : defaults ? Defaults(storey, space, sides, net, ground) : [];
            var olds = _oldOpenings.GetValueOrDefault(roomKey);

            // What was done by hand to a door the rules made before: kept.
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (olds?.GetValueOrDefault((string)e.Item["key"]!) is not { } old) continue;
                if (old.Moved is { } moved)
                {
                    if (e.Side is { } p && OnSide(p, moved)) e.Item["at"] = J(moved);
                    else _warnings.Add($"„{space.Id}”'s {(string?)e.Item["kind"]} moved by hand is no longer on the side its rule puts it: back where the rule says.");
                }
                if (old.Hand != null) e.Item["hand"] = old.Hand.DeepClone();
                if (old.Face != null) e.Item["face"] = old.Face.DeepClone();
                if (old.Type is { } t && m.Get(t) is { } tt) { e.Item["type"] = t; entries[i] = e with { Type = tt }; }
                if (old.Sill is { } sill) e.Item["sill"] = sill;
            }
            // The user's own entries (added in the configurator): kept where they stood.
            var ruleKeys = entries.Select(e => (string)e.Item["key"]!).ToHashSet();
            foreach (var old in olds?.Values.Where(o => !o.Rule && !ruleKeys.Contains((string)o.Item["key"]!)) ?? [])
            {
                var item = (JsonObject)old.Item.DeepClone();
                item.Remove("fill");
                if (old.Here is { } mv) item["at"] = J(mv);
                foreach (var (k, v) in new[] { ("hand", old.Hand), ("face", old.Face) }) if (v != null) item[k] = v.DeepClone();
                if (old.Type != null) item["type"] = old.Type;
                if (old.Sill is { } sl) item["sill"] = sl;
                if ((string?)item["type"] is not { } tid || m.Get(tid) is not { } type) continue;
                entries.Add(new Entry(item, null, type, false));
            }

            // Each one checked against its wall as it is now (the hand-placed doors put back, the rooms' before it): one that
            // does not fit is left out and said, so the build never stops on a door.
            var list = new JsonArray();
            var glazed = 0.0;
            foreach (var e in entries)
            {
                var at = Args.PointOf(e.Item["at"]!);
                var wall = WallThrough(at, walls);
                if (wall == null) { _warnings.Add($"„{space.Id}” on {storey}: no wall there for its {(string?)e.Item["kind"]} „{(string?)e.Item["key"]}”; left out."); continue; }
                var spec = SpecOf(e.Type);
                var sill = Json.Number(e.Item["sill"]) ?? spec.SillHeight;
                try { Openings.CheckFits(m, wall, Openings.AlongOf(wall, at), sill, spec.Width, spec.Height); }
                catch (CommandException ex) { _warnings.Add($"„{space.Id}” on {storey}: its {(string?)e.Item["kind"]} „{(string?)e.Item["key"]}” does not fit there ({ex.Message}); left out."); continue; }
                if (!spec.IsDoor) glazed += spec.Width * spec.Height;
                e.Item["type"] = e.Type.Id;
                list.Add((JsonNode)e.Item);
            }
            if (Habitable.Contains(Fn(space)) || entries.Any(e => e.Item["glazing"] != null))
            {
                var share = Glazing(stated);
                _glazing.Add((JsonNode)new JsonObject
                {
                    ["storey"] = storey, ["space"] = space.Id, ["net"] = Math.Round(net, 3), ["share"] = share,
                    ["needed"] = Math.Round(share * net, 3), ["glazed"] = Math.Round(glazed, 3), ["ok"] = glazed >= share * net - 1e-9,
                });
                if (glazed < share * net - 1e-9) _warnings.Add($"„{space.Id}” on {storey}: glazed {glazed:0.00} m², less than {share:0.###} of its {net:0.00} m² net floor ({share * net:0.00} m²; indicative).");
            }
            if (list.Count == 0 && olds == null) return;
            foreach (var node in list) ((JsonObject)node!).Remove("glazing");
            Cmd("architecture.setRoomOpenings", new JsonObject { ["id"] = roomId, ["on"] = list.Count > 0 || RoomOpenings.IsOn(room), ["items"] = list });
            Count("openingRules");

            // The ids they had, the layout's key on each door and window, the rules' keys on the room.
            room = m.Get(roomId)!;
            var attrs = room.CloneAttrs();
            foreach (var node in (attrs[RoomOpenings.Key] as JsonObject)?["items"] as JsonArray ?? [])
            {
                if (node is not JsonObject it || (string?)it["fill"] is not { } fid || m.Get(fid) is not { } fill) continue;
                var key = (string)it["key"]!;
                var opening = Openings.OpeningOf(m, fid)?.Id;
                if (olds?.GetValueOrDefault(key) is { } old)
                {
                    if (old.FillId is { } was && RenameElement(ctx, fid, was, old.Name)) { fid = was; it["fill"] = was; _keptOpenings++; }
                    if (old.OpeningId is { } wasOpening && opening != null) RenameElement(ctx, opening, wasOpening);
                }
                fill = m.Get(fid)!;
                var fa = fill.CloneAttrs();
                fa[Key] = new JsonObject { ["layout"] = layoutName, ["key"] = $"{roomKey}|opening|{key}" };
                ctx.Replace(fill.With(attrs: fa));
                Count(fill.Class == IfcClass.Door ? "doors" : "windows");
            }
            attrs[RuleKeysKey] = new JsonArray([.. entries.Where(e => e.Rule).Select(e => (JsonNode)(string)e.Item["key"]!)]);
            ctx.Replace(room.With(attrs: attrs));
        }

        double Glazing(JsonArray? stated) => Json.Number(rules["glazing"]) is { } g && g > 0 && g < 1 ? g
            : stated?.OfType<JsonObject>().Select(i => Json.Number(i["glazing"])).FirstOrDefault(x => x is > 0 and < 1) ?? DefaultGlazing;

        static bool OnSide(Side p, Vec2 at)
        {
            var (a, b) = (p.A, p.B);
            var d = (b - a).Normalized();
            var t = Vec2.Dot(at - a, d);
            return Math.Abs(Vec2.Cross(d, at - a)) < 2e-3 && t > -1e-3 && t < (b - a).Length + 1e-3;
        }

        /// <summary>The wall of <paramref name="walls"/> a point lies in (on its axis, or within its thickness: a configurator entry's point is on the room's side), the nearest.</summary>
        Entity? WallThrough(Vec2 at, IReadOnlyList<string> walls)
        {
            Entity? best = null;
            var bestDistance = double.MaxValue;
            foreach (var id in walls)
            {
                if (ctx.Model.Get(id) is not { } wall) continue;
                var (a, b) = (Walls.Start(wall), Walls.End(wall));
                var d = b - a;
                if (d.Length < 1e-9) continue;
                var t = Vec2.Dot(at - a, d) / d.Length;
                var distance = Math.Abs(Vec2.Cross(d, at - a)) / d.Length;
                var fr = Openings.FrameOf(ctx.Model, wall);
                if (t < -1e-6 || t > d.Length + 1e-6 || distance > Math.Max(Math.Abs(fr.YMin), Math.Abs(fr.YMax)) + 2e-3 || distance >= bestDistance) continue;
                (best, bestDistance) = (wall, distance);
            }
            return best;
        }

        // ─── Items as the rules state them ───────────────────────────────

        List<Entry> Stated(string storey, LayoutSpace space, List<Side> sides, JsonArray items, double net, bool ground)
        {
            var o = new List<Entry>();
            var n = 0;
            foreach (var node in items)
            {
                if (node is not JsonObject item) continue;
                // The function's defaults among the items (decision 3812): {defaults: true} all of them, {defaults: "doors"} its doors
                // (the hall's entrance and the need lines' doors with them), so a list can change the windows and keep the doors.
                if (item["defaults"] is JsonValue dv)
                {
                    var doorsOnly = dv.TryGetValue<string>(out var ds) && ds == "doors";
                    if (doorsOnly || (dv.TryGetValue<bool>(out var all) && all))
                        o.AddRange(Defaults(storey, space, sides, net, ground).Where(e => !doorsOnly || (string?)e.Item["kind"] == "door"));
                    continue;
                }
                var kind = (string?)item["kind"] == "window" ? "window" : "door";
                var type = JoineryType(item["type"] ?? item["typeId"], kind, kind == "door" ? DoorTypeName : WindowTypeName);
                var key = (string?)item["key"] ?? $"{kind}{++n}";
                if (kind == "window" && item["glazing"] is JsonNode g && !(g is JsonValue gv && gv.TryGetValue<bool>(out var gb) && !gb))
                {
                    var share = Json.Number(g) is { } x && x > 0 && x < 1 ? x : Json.Number(rules["glazing"]) ?? DefaultGlazing;
                    // A list of façades (decision 3812): those façades' sides filled in the list's order, the longest first on each.
                    if (item["facade"] is JsonArray fl)
                    {
                        var rank = fl.Select(x => ((string?)x)?.ToUpperInvariant()).ToList();
                        var listed = ShellSides(sides).Where(p => rank.Contains(p.Facade)).ToList();
                        o.AddRange(Windows(listed, type, share * net, key, roundRobin: false, Json.Number(item["sill"]), p => rank.IndexOf(p.Facade)));
                        continue;
                    }
                    var f = ((string?)item["facade"])?.ToUpperInvariant();
                    var pieces = ShellSides(sides).Where(p => f is null or "ANY" || p.Facade == f).ToList();
                    o.AddRange(Windows(pieces, type, share * net, key, roundRobin: true, Json.Number(item["sill"])));
                    continue;
                }
                var piece = SideFor(space, sides, item) ?? throw new CommandException($"„{space.Id}” on {storey}: no side {((item["toward"] is { } t) ? $"toward {t.ToJsonString().Trim('"')}" : $"on the {(string?)item["facade"]} façade")} for its {kind}.");
                var count = Math.Max(1, (int)(Json.Number(item["count"]) ?? 1));
                for (var c = 0; c < count; c++)
                {
                    var at = Place(piece, item, c, count);
                    var it = new JsonObject { ["key"] = count > 1 ? $"{key}.{c + 1}" : key, ["kind"] = kind, ["at"] = J(at) };
                    if (Json.Number(item["sill"]) is { } sill) it["sill"] = sill;
                    o.Add(new Entry(it, piece, type, true));
                }
            }
            return o;
        }

        /// <summary>Where on its side: the middle moved by <c>offset</c>, or <c>offset</c> from its <c>from</c> end; several spread evenly.</summary>
        static Vec2 Place(Side p, JsonObject item, int c, int count)
        {
            var (a, b) = (p.A, p.B);
            var d = (b - a).Normalized();
            var len = (b - a).Length;
            if (count > 1) return a + d * (len * (c + 0.5) / count);
            var offset = Json.Number(item["offset"]) ?? 0;
            return (string?)item["from"] switch
            {
                "start" => a + d * offset,
                "end" => b - d * offset,
                _ => (a + b) * 0.5 + d * offset,
            };
        }

        /// <summary>The side an item names: toward a space (or <c>outside</c>, or the first of a list that touches), or on a façade (N, S, E, W, any).</summary>
        Side? SideFor(LayoutSpace space, List<Side> sides, JsonObject item)
        {
            if (item["toward"] is { } towardNode)
            {
                var names = towardNode is JsonArray arr ? arr.Select(x => (string?)x).OfType<string>().ToList() : [(string?)towardNode ?? ""];
                foreach (var toward in names)
                {
                    var other = toward == LayoutText.Outside ? -1 : plan.Layout.Programme.Select((p, i) => (p.Id, i)).Where(x => x.Id == toward).Select(x => x.i).DefaultIfEmpty(-2).First();
                    if (sides.Where(p => p.Other == other).MaxBy(p => p.Length) is { } hit) return hit;
                }
                return null;
            }
            if (((string?)item["facade"])?.ToUpperInvariant() is { } f)
            {
                if (f == "ANY") return ShellSides(sides).MaxBy(p => p.Length);
                if (Facades.Contains(f)) return ShellSides(sides).Where(p => p.Facade == f).MaxBy(p => p.Length);
            }
            throw new CommandException($"„{space.Id}”'s {(string?)item["kind"] ?? "door"}: say toward which space it goes (toward) or on which façade (facade: N, S, E, W or any).");
        }

        static IEnumerable<Side> ShellSides(List<Side> sides) => sides.Where(p => p.Role == SegmentRoles.Shell);

        /// <summary>Which way a shell piece of a space faces: N, S, E or W (the outside's side of it).</summary>
        /// <remarks>Named in the project's plan: a layout turned in it (<c>frame:</c>) names its sides by where they face once turned.</remarks>
        string FacadeOf(SpacePlan sp, Piece p)
        {
            var local = p.Vertical ? new Vec2(p.Low == sp.Index ? 1 : -1, 0) : new Vec2(0, p.Low == sp.Index ? 1 : -1);
            var n = _frame.Turn(local);
            return Math.Abs(n.X) >= Math.Abs(n.Y) ? (n.X > 0 ? "E" : "W") : (n.Y > 0 ? "N" : "S");
        }

        /// <summary>Which way a leaning shell side faces (its outward normal, the building on its left): the nearest of N, S, E, W.</summary>
        internal static string FacadeOf(Vec2 a, Vec2 b)
        {
            var d = (b - a).Normalized();
            var (nx, ny) = (d.Y, -d.X);
            return Math.Abs(nx) >= Math.Abs(ny) ? (nx > 0 ? "E" : "W") : (ny > 0 ? "N" : "S");
        }

        // ─── The defaults by function ────────────────────────────────────

        List<Entry> Defaults(string storey, LayoutSpace space, List<Side> sides, double net, bool ground)
        {
            var o = new List<Entry>();
            var f = Fn(space);
            var neighbours = sides.Where(p => SegmentRoles.IsWall(p.Role) && p.Role != SegmentRoles.Shell)
                .Select(p => (Piece: p, Other: p.Other)).Where(x => x.Other >= 0 && Prog(x.Other).Kind == SpaceKinds.Room).ToList();
            bool OpenTo(params string[] fns) => sides.Any(p => p.Role == SegmentRoles.Open && p.Other is var x && x >= 0 && fns.Contains(Fn(Prog(x))));

            // A door toward the first of these functions it shares a wall with (null: any room), on the longest such side it fits.
            void Door(string typeName, params string[]?[] toward)
            {
                var type = JoineryType(rules["doorType"], "door", typeName);
                var w = SpecOf(type).Width;
                foreach (var fns in toward)
                {
                    var hit = neighbours.Where(x => (fns == null || fns.Contains(Fn(Prog(x.Other)))) && x.Piece.Length >= w + 0.3).OrderByDescending(x => x.Piece.Length).FirstOrDefault();
                    if (hit.Piece == null) continue;
                    o.Add(new Entry(new JsonObject { ["key"] = "door", ["kind"] = "door", ["at"] = J((hit.Piece.A + hit.Piece.B) * 0.5) }, hit.Piece, type, true));
                    return;
                }
            }

            if (f is "bedroom" or "office" or "dining")
            {
                Door(DoorTypeName, ["circulation"], ["living", "dining"], null);
                o.AddRange(Windows(ShellSides(sides).ToList(), JoineryType(rules["windowType"], "window", WindowTypeName), Glazing(null) * net, "window", roundRobin: false, null));
            }
            else if (f is "living" or "kitchen")
            {
                // A living room opens to the hall (a door, unless open to it), else to the kitchen; a kitchen open to the living room
                // or the hall is reached through it, else a door to the hall, else to the living room.
                if (f == "living" && !OpenTo("circulation")) Door(DoorTypeName, ["circulation"], OpenTo("kitchen", "dining") ? [] : ["kitchen", "dining"]);
                if (f == "kitchen" && !OpenTo("circulation", "living", "dining")) Door(DoorTypeName, ["circulation"], ["living", "dining"], null);
                o.AddRange(Windows(ShellSides(sides).ToList(), JoineryType(rules["windowType"], "window", WindowTypeName), Glazing(null) * net, "window", roundRobin: f == "living", null));
            }
            else if (Wet.Contains(f))
            {
                Door(NarrowDoorTypeName, ["circulation"], ["bedroom"], null);
                // An inner bathroom has none; one on the shell a small window high up.
                if (ShellSides(sides).MaxBy(p => p.Length) is { } shell)
                    o.AddRange(Windows([shell], JoineryType(rules["smallWindowType"], "window", SmallWindowTypeName), 0, "window", roundRobin: false, null));
            }
            else if (Service.Contains(f)) Door(NarrowDoorTypeName, ["circulation"], null);
            else if (f == "circulation") Entrance(ground, space, sides, o);
            else Door(DoorTypeName, ["circulation"]);
            NeedDoors(space, sides, o);
            return o;
        }

        /// <summary>The programme index of a space by its id (-1 when it has none).</summary>
        int IndexOf(LayoutSpace space) => plan.Layout.Programme.Select((p, i) => (p.Id, i)).Where(x => x.Id == space.Id).Select(x => x.i).DefaultIfEmpty(-1).First();

        /// <summary>
        /// The layout's <c>need a door b</c> lines (stage 4, decision 3587) honoured by the defaults: a room of <c>a</c> with no door
        /// toward a space of <c>b</c> yet gets one on the longest wall it shares with one, where the door fits (else the check says why).
        /// </summary>
        void NeedDoors(LayoutSpace space, List<Side> sides, List<Entry> o)
        {
            var k = IndexOf(space);
            foreach (var n in plan.Layout.Needs.Where(n => n.Kind == NeedKinds.Door && n.B != null))
            {
                if (!LayoutChecks.Resolve(plan.Layout, n.A).Contains(k)) continue;
                var b = LayoutChecks.Resolve(plan.Layout, n.B!).Where(x => x != k).ToList();
                if (o.Any(e => (string?)e.Item["kind"] == "door" && e.Side is { } p && b.Contains(p.Other))) continue;
                var f = Fn(space);
                var type = JoineryType(rules["doorType"], "door", Wet.Contains(f) || Service.Contains(f) ? NarrowDoorTypeName : DoorTypeName);
                var w = SpecOf(type).Width;
                var hit = sides.Where(p => SegmentRoles.IsWall(p.Role) && b.Contains(p.Other) && p.Length >= w + 0.3).MaxBy(p => p.Length);
                if (hit == null) continue;
                o.Add(new Entry(new JsonObject { ["key"] = $"need-door-{n.B}", ["kind"] = "door", ["at"] = J((hit.A + hit.B) * 0.5) }, hit, type, true));
            }
        }

        /// <summary>
        /// The entrance door: on the hall of the lowest storey (the first circulation room with a shell side, or the room
        /// <c>rules.entrance.room</c> names), on its shell side toward the street (<c>rules.entrance</c>: N, S, E or W, or
        /// <c>{facade, type, room}</c>), else its longest shell side; <c>entrance: false</c>, none.
        /// </summary>
        void Entrance(bool ground, LayoutSpace space, List<Side> sides, List<Entry> o)
        {
            var spec = rules["entrance"];
            if (_entrance || !ground || spec is JsonValue ev && ev.TryGetValue<bool>(out var eb) && !eb) return;
            var cfg = spec as JsonObject;
            if ((string?)cfg?["room"] is { } named && named != space.Id) return;
            var facade = (spec is JsonValue sv && sv.TryGetValue<string>(out var fs) ? fs : (string?)cfg?["facade"])?.ToUpperInvariant();
            var shell = ShellSides(sides).ToList();
            var piece = shell.Where(p => p.Facade == facade).MaxBy(p => p.Length) ?? shell.MaxBy(p => p.Length);
            if (piece == null) return;
            if (facade != null && piece.Facade != facade) _warnings.Add($"„{space.Id}” has no side on the {facade} façade: its entrance door is on its {piece.Facade} side.");
            var type = JoineryType(cfg?["type"] ?? rules["entranceType"], "door", EntranceTypeName);
            o.Add(new Entry(new JsonObject { ["key"] = "entrance", ["kind"] = "door", ["at"] = J((piece.A + piece.B) * 0.5) }, piece, type, true));
            _entrance = true;
        }

        /// <summary>
        /// Windows of a type on shell sides until their area reaches <paramref name="needed"/> (at least one): the longest side filled
        /// first (or those <paramref name="rank"/> puts first, decision 3812), or one on each side in turn (<paramref name="roundRobin"/>, a living room's façades); 0.40 m clear of a side's ends
        /// and 0.60 m between windows, spread evenly on each side.
        /// </summary>
        static List<Entry> Windows(List<Side> pieces, Entity type, double needed, string key, bool roundRobin, double? sill, Func<Side, int>? rank = null)
        {
            var spec = SpecOf(type);
            var (w, a) = (spec.Width, spec.Width * spec.Height);
            var want = Math.Max(1, (int)Math.Ceiling(needed / a - 1e-9));
            var order = pieces.OrderBy(p => rank?.Invoke(p) ?? 0).ThenByDescending(p => p.Length).ThenBy(p => p.Order.Item1).ThenBy(p => p.Order.Item2).ThenBy(p => p.Order.Item3).ToList();
            var cap = order.Select(p => Math.Max(0, (int)Math.Floor((p.Length - 0.8 + 0.6) / (w + 0.6) + 1e-9))).ToArray();
            var on = new int[order.Count];
            var placed = 0;
            if (roundRobin)
                for (var more = true; more && placed < want;)
                {
                    more = false;
                    for (var i = 0; i < order.Count && placed < want; i++)
                        if (on[i] < cap[i]) { on[i]++; placed++; more = true; }
                }
            else
                for (var i = 0; i < order.Count && placed < want; i++)
                {
                    var take = Math.Min(cap[i], want - placed);
                    on[i] = take;
                    placed += take;
                }
            var o = new List<Entry>();
            var n = 0;
            for (var i = 0; i < order.Count; i++)
                for (var c = 0; c < on[i]; c++)
                {
                    var (s, e) = (order[i].A, order[i].B);
                    var at = s + (e - s).Normalized() * ((e - s).Length * (c + 0.5) / on[i]);
                    var it = new JsonObject { ["key"] = $"{key}{++n}", ["kind"] = "window", ["at"] = J(at) };
                    if (sill is { } sl) it["sill"] = sl;
                    if (needed > 0) it["glazing"] = true;
                    o.Add(new Entry(it, order[i], type, true));
                }
            return o;
        }
    }
}
