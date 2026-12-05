using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// An array as a parametric group (decision 1183, Ionuț's of 05.12.2026; docs/plan-array-groups.md), stages 2 to 5: the source
/// edited in the array's edit mode carries its new place and shape to every copy (array.editSource); an item of a group or of
/// several elements matched member by member (<see cref="MemberKey"/>); each copy's overrides kept, shown and reset
/// (array.reset); an older project's arrays given both by <see cref="ItemsUpgrade"/>.
/// </summary>
public static partial class Arrays
{
    /// <summary>A member's key in an item of several elements or a group: the original's member and each copy's of the same key are one.</summary>
    public const string MemberKey = "arrayKey";

    /// <summary>The override of a copy's place or shape (what a move carries): moved, turned or reshaped by hand.</summary>
    public const string Geometry = "geometry";

    /// <summary>What a move carries but <see cref="Placement.Carry"/> does not say: a drafted shape, a path, an arc's rise.</summary>
    static readonly HashSet<string> ShapeKeys = ["shape", "path", PathCurve.Key];

    /// <summary>A mirror about an odd line: whatever it leaves alone, a move leaves alone.</summary>
    static readonly Placement2D Probe = Placement2D.Mirror(new Vec2(1234.5, -987.25), new Vec2(1240.75, -970.5));

    /// <summary>The elements an item is: a group's members, an element itself.</summary>
    static List<string> Members(IModelView m, IEnumerable<string> ids) => Groups.Expand(m, ids).Elements.Where(id => m.Get(id) != null).ToList();

    /// <summary>Whether an item is one element (not a group, not several).</summary>
    static bool Single(IModelView m, Item i) => i.Ids is [var one] && m.Get(one) is { } e && e.Class != Groups.Class;

    /// <summary>The original's members and a copy's, one for one: the copy itself for one element, else by <see cref="MemberKey"/> (and class).</summary>
    public static List<(string Source, string Copy)> Pairs(IModelView m, Item source, Item copy)
    {
        if (Single(m, source) && Single(m, copy))
            return m.Get(source.Ids[0])!.Class == m.Get(copy.Ids[0])!.Class ? [(source.Ids[0], copy.Ids[0])] : [];
        var theirs = new Dictionary<string, Entity>();
        foreach (var id in Members(m, copy.Ids)) if (m.Get(id) is { } e && e.Str(MemberKey) is { } k) theirs.TryAdd(k, e);
        var o = new List<(string, string)>();
        foreach (var id in Members(m, source.Ids))
            if (m.Get(id) is { } e && e.Str(MemberKey) is { } k && theirs.TryGetValue(k, out var c) && c.Class == e.Class) o.Add((id, c.Id));
        return o;
    }

    /// <summary>An override's name: the attribute's, prefixed by the member's key in an item of several.</summary>
    static string OKey(IModelView m, Item source, string sourceId, string attr) => Single(m, source) ? attr : $"{m.Get(sourceId)?.Str(MemberKey)}/{attr}";

    static bool Overridden(IModelView m, Item source, Item item, string sourceId, string attr) => item.Overrides?.Contains(OKey(m, source, sourceId, attr)) == true;

    /// <summary>An element's attributes carried by <paramref name="t"/>, as its module would carry them (without an edit) or as the platform does.</summary>
    static JsonObject CarriedAttrs(IModelView m, IServices? s, Entity e, Placement2D t)
    {
        var own = s?.All<IElementPlacement>().FirstOrDefault(p => p.Handles(e));
        return own?.Carried(m, e, t) ?? Placement.Carry(e, t);
    }

    /// <summary>The attributes that say where an element is or its shape: those a move changes, and its shape's.</summary>
    static HashSet<string> Placed(IModelView m, IServices? s, Entity e, bool withShape = true)
    {
        var c = CarriedAttrs(m, s, e, Probe);
        var o = c.Select(p => p.Key).Union(e.Attrs.Select(p => p.Key)).Where(k => !JsonNode.DeepEquals(c[k], e.Attrs[k])).ToHashSet();
        if (withShape) foreach (var k in ShapeKeys) if (e.Attrs[k] != null) o.Add(k);
        return o;
    }

    /// <summary>
    /// What a copy has where it follows the original: its place and shape the original's carried by the rule, a height the
    /// original's raised by the rule's rise (a row going up, a grid's levels), anything else the original's own.
    /// </summary>
    sealed class Expect(IModelView m, IServices? s, Entity source, Pose from, Pose to, IReadOnlyList<string> rise, IReadOnlySet<string> placed)
    {
        JsonObject? _carried;
        JsonObject Carried => _carried ??= CarriedAttrs(m, s, source, Pose.Between(from, to) with { Rise = to.Z - from.Z });

        public JsonNode? Of(string key)
        {
            if (placed.Contains(key)) return Carried[key];
            if (rise.Contains(key) && Json.Number(source.Attrs[key]) is { } v) return Math.Round((v + to.Z - from.Z) * 1e6) / 1e6;
            return source.Attrs[key];
        }
    }

    /// <summary>Two attribute values the same, numbers within a micrometre (what a carry rounds).</summary>
    static bool Near(JsonNode? a, JsonNode? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a is JsonValue va && b is JsonValue vb && va.GetValueKind() == JsonValueKind.Number && vb.GetValueKind() == JsonValueKind.Number)
            return Math.Abs((Json.Number(a) ?? 0) - (Json.Number(b) ?? 0)) < 1e-6;
        if (a is JsonArray aa && b is JsonArray ba) return aa.Count == ba.Count && aa.Zip(ba).All(p => Near(p.First, p.Second));
        if (a is JsonObject ao && b is JsonObject bo) return ao.Count == bo.Count && ao.All(p => bo.ContainsKey(p.Key) && Near(p.Value, bo[p.Key]));
        return JsonNode.DeepEquals(a, b);
    }

    /// <summary>Each member of an original of several elements or a group keyed afresh (its copies, made after, take the same keys).</summary>
    static void GiveKeys(ICommandContext ctx, Item original)
    {
        if (Single(ctx.Model, original)) return;
        foreach (var id in Members(ctx.Model, original.Ids))
            if (ctx.Model.Get(id) is { } e)
            {
                var attrs = e.CloneAttrs();
                attrs[MemberKey] = ctx.NewId();
                ctx.Replace(e.With(attrs: attrs));
            }
    }

    /// <summary>The array an element is in (an item's own id, or a member of an item's group), and which item.</summary>
    public static (Entity Array, int Index)? ItemOf(IModelView m, string id)
    {
        if (Of(m, id) is { } found) return found;
        foreach (var a in All(m))
        {
            var items = Items(a);
            for (var i = 0; i < items.Count; i++) if (Members(m, items[i].Ids).Contains(id)) return (a, i);
        }
        return null;
    }

    static void Mark(List<string> overrides, string key, bool on)
    {
        if (on) { if (!overrides.Contains(key)) overrides.Add(key); }
        else overrides.Remove(key);
    }

    /// <summary>
    /// After a command: each copy it changed on its own keeps what now differs from what the array gives it (an attribute, or
    /// <see cref="Geometry"/> for its place or shape), and lets go of what it was given back. Changes made the same way to the
    /// original and its copies (the whole array moved, or edited with all its items selected) are not overrides.
    /// </summary>
    static void Record(ICommandContext ctx, IEdit edit)
    {
        var m = ctx.Model;
        var changes = edit.EntityChanges.Where(c => c.Before != null && c.After != null).GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        if (changes.Count == 0) return;
        foreach (var array in All(m).ToList())
        {
            var items = Items(array);
            if (items.Count < 2) continue;
            var source = items[0];
            var any = false;
            for (var i = 1; i < items.Count; i++)
            {
                var item = items[i];
                if (!Members(m, item.Ids).Any(changes.ContainsKey)) continue;
                var over = new List<string>(item.Overrides ?? []);
                foreach (var (s, c) in Pairs(m, source, item))
                {
                    if (!changes.TryGetValue(c, out var ch) || m.Get(s) is not { } src || m.Get(c) is not { } copy) continue;
                    var placed = Placed(m, ctx.Services, src);
                    placed.UnionWith(Placed(m, ctx.Services, copy));
                    var e = new Expect(m, ctx.Services, src, source.At, item.At, ElementRise.KeysOf(src, ctx.Describe(src.Class)), placed);
                    var geometry = false;
                    foreach (var k in Changed(ch.Before!, ch.After!).Where(k => !Never.Contains(k)))
                    {
                        if (placed.Contains(k)) { geometry = true; continue; }
                        Mark(over, OKey(m, source, s, k), !Near(copy.Attrs[k], e.Of(k)));
                    }
                    if (geometry) Mark(over, OKey(m, source, s, Geometry), placed.Any(k => !Never.Contains(k) && !Near(copy.Attrs[k], e.Of(k))));
                }
                if (over.Count == (item.Overrides?.Count ?? 0) && over.All(x => item.Overrides?.Contains(x) == true)) continue;
                items[i] = item with { Overrides = over };
                any = true;
            }
            if (!any) continue;
            var attrs = array.CloneAttrs();
            attrs["items"] = ItemsJson(items);
            ctx.Replace(array.With(attrs: attrs));
        }
    }

    static void RegisterParametric(IModuleRegistry r)
    {
        // The source edited in the array's edit mode (decision 1183, stage 2): {id (the array or any item), command, args}. The command
        // runs on the original as it would alone; what it changed of the original's place or shape reaches every copy that has no
        // override of its own there, carried into the copy's place by the rule (its sizes, type and properties reach them as
        // always). One undo step.
        r.Command("array.editSource", "Edit the array's source", (ctx, a) =>
        {
            var array = Get(ctx.Model, a);
            var command = (string?)a["command"] ?? throw new CommandException("Which command, on the array's source?");
            if (command.StartsWith("array.", StringComparison.Ordinal) || command is "element.array")
                throw new CommandException($"„{command}” changes an array, not its source.");
            var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Nothing can run here.");
            var run = catalog.Command(command) ?? throw new CommandException($"Unknown command „{command}”.");
            if (Members(ctx.Model, Items(array).FirstOrDefault()?.Ids ?? []).Count == 0) throw new CommandException("The array's source is gone: its copies stay as they are.");
            var args = a["args"] as JsonObject ?? [];
            // What the source was, and its types, to tell what the command changed of it.
            var m = ctx.Model;
            var members = Members(m, Items(array)[0].Ids);
            var before = members.Select(m.Get).OfType<Entity>().ToList();
            var typed = members.Select(id => m.RelationRelating(id, IfcClass.RelDefinesByType)).OfType<Relation>().DistinctBy(r => r.Id).ToList();
            var result = run.Handler(ctx, (JsonObject)args.DeepClone());
            var changes = before.Select(b => new Change<Entity>(b.Id, b, m.Get(b.Id), 0)).Where(c => c.After != null && !ReferenceEquals(c.Before, c.After)).ToList();
            var relations = typed.Select(r => new Change<Relation>(r.Id, r, m.GetRelation(r.Id), 0))
                .Concat(members.Select(id => m.RelationRelating(id, IfcClass.RelDefinesByType)).OfType<Relation>().Where(r => typed.All(t => t.Id != r.Id)).Select(r => new Change<Relation>(r.Id, null, r, 0)))
                .ToList();
            // A type given to the source reaches the copies as it does outside the edit mode.
            Retype.Copies(ctx, relations, command, args);
            if (ctx.Model.Get(array.Id) is { } still) Propagate(ctx, changes, still, geometry: true);
            return result?.DeepClone();
        });

        // A copy given back what the array gives it (decision 1183, stage 4): {id (a copy, or a member of one), keys (its overrides
        // to reset; all when none)}: its attributes the original's, its place and shape where the rule puts the original. One undo step.
        r.Command("array.reset", "Reset to the array", (ctx, a) =>
        {
            var m = ctx.Model;
            var id = (string?)a["id"] ?? throw new CommandException("Which copy?");
            var (array, index) = ItemOf(m, id) ?? throw new CommandException("This is not in an array.");
            if (index == 0) throw new CommandException("This is the array's source: its copies follow it.");
            var only = a["keys"] is JsonArray ks ? ks.Select(x => (string?)x).OfType<string>().ToHashSet() : null;
            var items = Items(array);
            var (source, item) = (items[0], items[index]);
            var over = new List<string>(item.Overrides ?? []);
            var reset = 0;
            foreach (var (s, c) in Pairs(m, source, item))
            {
                if (m.Get(s) is not { } src || m.Get(c) is null) continue;
                var prefix = Single(m, source) ? "" : $"{src.Str(MemberKey)}/";
                var mine = over.Where(k => k.StartsWith(prefix, StringComparison.Ordinal) && (only == null || only.Contains(k))).ToList();
                if (mine.Count == 0) continue;
                var placed = Placed(m, ctx.Services, src);
                placed.UnionWith(Placed(m, ctx.Services, m.Get(c)!));
                var e = new Expect(m, ctx.Services, src, source.At, item.At, ElementRise.KeysOf(src, ctx.Describe(src.Class)), placed);
                if (mine.Contains(prefix + Geometry))
                {
                    // Carried back as a move would (what its module drives with it), then any shape of its own given back.
                    if (Rigid(m.Get(c)!.Attrs, k => e.Of(k)) is { } t)
                    {
                        _placing++;
                        try { ElementTransform.Run(ctx, new JsonObject { ["ids"] = new JsonArray(c), ["op"] = "move" }, t); }
                        finally { _placing--; }
                    }
                    if (m.Get(c) is { } moved)
                    {
                        var attrs = moved.CloneAttrs();
                        var any = false;
                        foreach (var k in placed.Where(k => !Never.Contains(k) && !Near(moved.Attrs[k], e.Of(k))))
                        {
                            if (e.Of(k) is { } v) attrs[k] = v.DeepClone(); else attrs.Remove(k);
                            any = true;
                        }
                        if (any) ctx.Replace(moved.With(attrs: attrs));
                    }
                }
                if (m.Get(c) is { } copy)
                {
                    var attrs = copy.CloneAttrs();
                    var any = false;
                    foreach (var k in mine.Select(x => x[prefix.Length..]).Where(k => k != Geometry && !Never.Contains(k)))
                    {
                        if (e.Of(k) is { } v) attrs[k] = v.DeepClone(); else attrs.Remove(k);
                        any = true;
                    }
                    if (any) ctx.Replace(copy.With(attrs: attrs));
                }
                foreach (var k in mine) over.Remove(k);
                reset += mine.Count;
            }
            if (ctx.Model.Get(array.Id) is { } now)
            {
                var all = Items(now);
                all[index] = all[index] with { Overrides = over };
                var attrs = now.CloneAttrs();
                attrs["items"] = ItemsJson(all);
                ctx.Replace(now.With(attrs: attrs));
            }
            return new JsonObject { ["reset"] = reset };
        });
    }

    /// <summary>
    /// The move (and turn) that carries an element's points where <paramref name="want"/> says they go, when it is one: its ends,
    /// its point, its outline's first corners (and its rotation); null when nothing places it or its shape differs.
    /// </summary>
    static Placement2D? Rigid(JsonObject now, Func<string, JsonNode?> want)
    {
        var pairs = new List<(Vec2 From, Vec2 To)>();
        void Add(JsonNode? p, JsonNode? q)
        {
            if (Args.TryPoint(p) is { } a && Args.TryPoint(q) is { } b) pairs.Add((a, b));
        }
        foreach (var k in new[] { "start", "end", "at", "a", "b" }) Add(now[k], want(k));
        foreach (var k in new[] { "contour", "points" })
            if (now[k] is JsonArray pa && want(k) is JsonArray pb && pa.Count == pb.Count)
                for (var i = 0; i < Math.Min(2, pa.Count); i++) Add(pa[i], pb[i]);
        if (pairs.Count == 0) return null;
        var (p0, q0) = pairs[0];
        var far = pairs.FindIndex(1, x => (x.From - p0).Length > 1e-6);
        double turn;
        if (far > 0)
        {
            var (d0, d1) = (pairs[far].From - p0, pairs[far].To - q0);
            if (Math.Abs(d0.Length - d1.Length) > 1e-6) return null;
            turn = Math.Atan2(d1.Y, d1.X) - Math.Atan2(d0.Y, d0.X);
        }
        else turn = ((Json.Number(want("rotation")) ?? 0) - (Json.Number(now["rotation"]) ?? 0)) * Math.PI / 180;
        if ((q0 - p0).Length < 1e-9 && Math.Abs(turn) < 1e-12) return null;
        return new Placement2D(p => Rot(p - p0, turn) + q0, turn, false);
    }

    /// <summary>
    /// An older project's arrays (decision 1183, stages 3 and 4): the members of an original of several elements or a group keyed,
    /// each copy's taking the key of the original's member of the same class in the same place in it; then each copy's overrides
    /// found by comparing it with the original (its attributes, and its place). Run once: an array of this build says its
    /// copies' overrides, none too.
    /// </summary>
    public sealed class ItemsUpgrade : IProjectUpgrade
    {
        public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
        {
            var arrays = entities.Where(e => e.Class == Class && e.Attrs["items"] is JsonArray its && its.Skip(1).Any(x => x is JsonObject o && o["overrides"] == null)).ToList();
            if (arrays.Count == 0) return (entities, relations);
            var m = new ModelSnapshot(entities, relations);
            var changed = new Dictionary<string, Entity>();
            // The keys first.
            foreach (var array in arrays)
            {
                var items = Items(array);
                if (items.Count < 2 || Single(m, items[0])) continue;
                var source = Members(m, items[0].Ids).Select(m.Get).OfType<Entity>().ToList();
                if (items.All(i => Members(m, i.Ids).All(id => m.Get(id)?.Str(MemberKey) != null))) continue;
                for (var n = 0; n < items.Count; n++)
                {
                    var mine = Members(m, items[n].Ids).Select(m.Get).OfType<Entity>().ToList();
                    foreach (var cls in source.Select(e => e.Class).Distinct())
                    {
                        var (theirs, ours) = (source.Where(e => e.Class == cls).ToList(), mine.Where(e => e.Class == cls).ToList());
                        for (var j = 0; j < Math.Min(theirs.Count, ours.Count); j++)
                        {
                            var attrs = ours[j].CloneAttrs();
                            attrs[MemberKey] = $"{array.Id}.{source.IndexOf(theirs[j])}";
                            changed[ours[j].Id] = ours[j].With(attrs: attrs);
                        }
                    }
                }
            }
            if (changed.Count > 0)
            {
                entities = entities.Select(e => changed.GetValueOrDefault(e.Id, e)).ToList();
                m = new ModelSnapshot(entities, relations);
            }
            // Then each copy's overrides.
            var upgraded = new Dictionary<string, Entity>();
            foreach (var array in arrays)
            {
                var items = Items(array);
                if (items.Count < 2) continue;
                var source = items[0];
                for (var i = 1; i < items.Count; i++)
                {
                    var over = new List<string>();
                    foreach (var (s, c) in Pairs(m, source, items[i]))
                    {
                        var (src, copy) = (m.Get(s)!, m.Get(c)!);
                        var placed = Placed(m, null, src, withShape: false);
                        placed.UnionWith(Placed(m, null, copy, withShape: false));
                        var e = new Expect(m, null, src, source.At, items[i].At, ElementRise.KeysOf(src, null), placed);
                        foreach (var k in src.Attrs.Select(p => p.Key).Union(copy.Attrs.Select(p => p.Key)))
                        {
                            // A drafted shape's or a module's own shape is not told from the platform's carry here: left as the copy has it.
                            if (Never.Contains(k) || ShapeKeys.Contains(k) || placed.Contains(k)) continue;
                            if (!Near(copy.Attrs[k], e.Of(k))) over.Add(OKey(m, source, s, k));
                        }
                        if (placed.Any(k => !Never.Contains(k) && !Near(copy.Attrs[k], e.Of(k)))) over.Add(OKey(m, source, s, Geometry));
                    }
                    items[i] = items[i] with { Overrides = over };
                }
                var attrs = array.CloneAttrs();
                attrs["items"] = ItemsJson(items);
                upgraded[array.Id] = array.With(attrs: attrs);
            }
            return (entities.Select(e => upgraded.GetValueOrDefault(e.Id, e)).ToList(), relations);
        }
    }
}
