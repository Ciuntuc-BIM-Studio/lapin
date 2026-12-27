using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Dimension chains and groups (forum topic 415, Rychlas: D, E, F; docs/plan-dimension-chains.md stage D3). A chain is a
/// string as it always was (one dimension object, one dimension line). A group is the strings that share a <see cref="GroupKey"/>,
/// stacked from what they measure outward: the first at its offset from the reference (the farthest point it measures across its
/// line: the wall face, the room's side), each other at its gap from the chain before. Neither distance is stored: both are read
/// from where the lines and points are (<see cref="Chains"/>), so a typed distance moves the dimension lines only (<c>at</c>),
/// never what they measure. Exterior and room dimensions make their strings a group; hand-placed strings are grouped by
/// <c>drafting.groupDimensions</c>.
/// <para>
/// Stage D4 (forum topic 413, Leo9idas): a generated string remembers what made it (<see cref="GeneratorKey"/>: exterior or room;
/// the walls or rooms in its own attributes; the run's own rules over the project's, <see cref="RulesKey"/>). With the project's
/// <c>liveGenerated</c> on, <see cref="Live"/> makes again, in the command's undo step, only the groups whose walls, openings or
/// rooms the command changed. What the user did survives a group made again (<see cref="Regen"/>): a point taken out stays out
/// (<see cref="OutKey"/>), a string taken out of the group is the user's and its kind is not made again (<see cref="SkipKey"/>),
/// a group moved off its wall keeps its distances (live only), and a value moved by hand stays on its segment
/// (<see cref="DimensionSegments.Carry"/>).
/// </para>
/// </summary>
public static class DimensionGroups
{
    /// <summary>The group a string belongs to.</summary>
    public const string GroupKey = "dimGroup";
    /// <summary>What made a string: <c>exterior</c> or <c>room</c>.</summary>
    public const string GeneratorKey = "generator";
    /// <summary>The run's own rules over the project's (the command's <c>settings</c>), when it had some.</summary>
    public const string RulesKey = "genRules";
    /// <summary>The points the user took out of a generated string, by what they held on (<see cref="DimensionSegments.RefKey"/>).</summary>
    public const string OutKey = "genOut";
    /// <summary>The kinds of string the user took out of a generated group: not made again in it.</summary>
    public const string SkipKey = "genSkip";

    public static readonly string[] Generators = ["exterior", "room"];

    /// <summary>The attributes a generated string has that a string the user owns has not.</summary>
    static readonly string[] Generated = [GroupKey, GeneratorKey, RulesKey, OutKey, SkipKey, ExteriorDimensions.Key, ExteriorDimensions.WallsKey, RoomDimensions.RoomKey, RoomDimensions.StringKey, RoomDimensions.ChainKey];

    /// <summary>Two lines this close in direction (cos 1°) are parallel; strings whose normals are this close face the same way.</summary>
    const double Parallel = 0.99985;

    public static string? GroupOf(Entity e) => e.Str(GroupKey);
    public static bool IsGenerated(Entity e) => e.Str(GeneratorKey) is { } g && Generators.Contains(g);

    /// <summary>Which string of its group a generated string is: its exterior kind, or a room string's (none: details).</summary>
    public static string KindOf(JsonObject attrs) => (string?)attrs[ExteriorDimensions.Key] ?? (string?)attrs[RoomDimensions.StringKey] ?? "details";

    /// <summary>What a generated string measures: its facade's walls, or its rooms.</summary>
    public static IEnumerable<string> Sources(JsonObject attrs)
    {
        foreach (var w in attrs[ExteriorDimensions.WallsKey] as JsonArray ?? []) if ((string?)w is { } s) yield return s;
        if ((string?)attrs[RoomDimensions.RoomKey] is { } r) yield return r;
        foreach (var x in attrs[RoomDimensions.ChainKey] as JsonArray ?? []) if ((string?)x is { } s) yield return s;
    }

    /// <summary>
    /// How a string lies: along <c>U</c>; <c>N</c> square to it, from what it measures towards its dimension line; the line's place
    /// along N; the reference (the farthest point it measures along N: the face it stands off); its extent along U.
    /// </summary>
    public sealed record Lie(Vec2 U, Vec2 N, double Line, double Ref, double Lo, double Hi)
    {
        public double Offset => Line - Ref;
    }

    /// <summary>How a string lies (its points as given, else as kept), or null when it has no direction.</summary>
    public static Lie? LieOf(JsonObject attrs, IReadOnlyList<Vec2>? pts = null, Vec2? way = null)
    {
        pts ??= Dimensions.Stations(attrs).Select(s => s.P).ToList();
        if (pts.Count < 2 || Dimensions.Along(attrs, pts[0], pts[^1]) is not { } u) return null;
        var n = u.Perp;
        var at = Args.PointOf(attrs["at"]);
        if (way is { } w) { if (Vec2.Dot(w, n) < 0) n = n * -1; }
        else
        {
            var mid = new Vec2(pts.Average(p => p.X), pts.Average(p => p.Y));
            if (Vec2.Dot(at - mid, n) < 0) n = n * -1;
        }
        return new Lie(u, n, Vec2.Dot(at, n), pts.Max(p => Vec2.Dot(p, n)), pts.Min(p => Vec2.Dot(p, u)), pts.Max(p => Vec2.Dot(p, u)));
    }

    /// <summary>One chain of a group: the string and how it lies along the group's way out.</summary>
    public sealed record Chain(Entity Dim, Lie Lie);

    /// <summary>The strings of <paramref name="dim"/>'s group on its view (itself alone when it has none).</summary>
    public static List<Entity> Members(IModelView m, Entity dim)
    {
        if (GroupOf(dim) is not { } g) return [dim];
        var view = dim.Str("viewId");
        return m.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && a.Str(GroupKey) == g && a.Str("viewId") == view && Dimensions.IsLinear(a)).ToList();
    }

    /// <summary>
    /// A group's chains from the reference outward, each lying along the first's way out (<paramref name="points"/>: a string's
    /// points as drawn now, else as kept).
    /// </summary>
    public static List<Chain> Chains(IReadOnlyList<Entity> members, Func<Entity, IReadOnlyList<Vec2>>? points = null)
    {
        Lie? first = null;
        var o = new List<Chain>();
        foreach (var d in members)
        {
            var pts = points?.Invoke(d) ?? Dimensions.Stations(d).Select(s => s.P).ToList();
            if (LieOf(d.Attrs, pts, first?.N) is not { } lie) continue;
            first ??= lie;
            o.Add(new Chain(d, lie));
        }
        return o.OrderBy(c => c.Lie.Line).ToList();
    }

    /// <summary>A chain's distance as Properties show it: the first's from the reference, another's from the chain before.</summary>
    public static double Distance(IReadOnlyList<Chain> chains, int i) => i == 0 ? chains[0].Lie.Offset : chains[i].Lie.Line - chains[i - 1].Lie.Line;

    /// <summary>What <c>drafting.dimension</c> says of a string's group: its id, the chain's place, how many, its distance.</summary>
    public static JsonObject? Info(IModelView m, Entity dim, Func<Entity, IReadOnlyList<Vec2>> points)
    {
        if (GroupOf(dim) is not { } g) return null;
        var chains = Chains(Members(m, dim), points);
        var i = chains.FindIndex(c => c.Dim.Id == dim.Id);
        if (i < 0) return null;
        var o = new JsonObject { ["id"] = g, ["index"] = i, ["count"] = chains.Count, ["ids"] = new JsonArray(chains.Select(c => (JsonNode)c.Dim.Id).ToArray()) };
        if (i == 0) o["offset"] = chains[0].Lie.Offset; else o["gap"] = Distance(chains, i);
        if (dim.Str(GeneratorKey) is { } gen) o["generator"] = gen;
        return o;
    }

    // ------------------------------------------------------------ the commands

    /// <summary>
    /// The dimension lines of <paramref name="ids"/> moved <paramref name="distance"/> off what they measure (negative: towards it),
    /// square to their line; in a group, the chain and every chain beyond it (the whole group when its first is among them). The
    /// measured points stay. Throws when a line would cross what it measures or the chain before. The ids moved.
    /// </summary>
    public static List<string> Offset(ICommandContext ctx, IReadOnlyList<Entity> dims, double distance, Func<Entity, IReadOnlyList<Vec2>> points)
    {
        var moves = new Dictionary<string, (Entity Dim, Vec2 By)>();
        var seen = new HashSet<string>();
        foreach (var dim in dims)
        {
            if (!seen.Add(GroupOf(dim) ?? dim.Id)) continue;
            var chains = Chains(Members(ctx.Model, dim), points);
            // The innermost of the group's chains named: it and those beyond it move.
            var from = chains.FindIndex(c => dims.Any(d => d.Id == c.Dim.Id));
            if (from < 0) continue;
            var lie = chains[from].Lie;
            if (from == 0 ? lie.Offset + distance <= 1e-6 : Distance(chains, from) + distance <= 1e-6)
                throw new CommandException(from == 0 ? "The dimension line would reach what it measures: move it less." : "The dimension line would reach the chain before it: move it less.");
            foreach (var c in chains.Skip(from)) moves.TryAdd(c.Dim.Id, (c.Dim, chains[0].Lie.N * distance));
        }
        foreach (var (dim, by) in moves.Values)
        {
            var attrs = dim.CloneAttrs();
            var at = Args.PointOf(attrs["at"]) + by;
            attrs["at"] = new JsonArray(at.X, at.Y);
            ctx.Replace(dim.With(attrs: attrs));
        }
        return moves.Keys.ToList();
    }

    /// <summary>
    /// Strings made one group (the group of the first of them that has one, else a new one; the other groups they belong to join it):
    /// parallel strings on one view, on the same side of what they measure. The group's id.
    /// </summary>
    public static string Group(ICommandContext ctx, IReadOnlyList<Entity> dims)
    {
        if (dims.Count < 2) throw new CommandException("Select two dimension strings or more to group.");
        if (dims.Select(d => d.Str("viewId")).Distinct().Count() > 1) throw new CommandException("Dimensions are grouped on one view.");
        var lies = dims.Select(d => (Dim: d, Lie: LieOf(d.Attrs))).ToList();
        if (lies.Any(x => x.Lie == null)) throw new CommandException("A dimension without a direction cannot be grouped.");
        var n0 = lies[0].Lie!.N;
        if (lies.Any(x => Math.Abs(Vec2.Dot(x.Lie!.U, lies[0].Lie!.U)) < Parallel)) throw new CommandException("Only parallel dimension strings are grouped.");
        if (lies.Any(x => Vec2.Dot(x.Lie!.N, n0) < 0)) throw new CommandException("The strings of a group stand on the same side of what they measure.");
        var id = dims.Select(GroupOf).FirstOrDefault(g => g != null) ?? ctx.NewId();
        var all = new Dictionary<string, Entity>();
        foreach (var d in dims) foreach (var x in Members(ctx.Model, d)) all.TryAdd(x.Id, x);
        foreach (var d in all.Values)
        {
            if (GroupOf(d) == id) continue;
            var attrs = d.CloneAttrs();
            attrs[GroupKey] = id;
            ctx.Replace(d.With(attrs: attrs));
        }
        return id;
    }

    /// <summary>
    /// Strings taken out of their group. A generated one becomes the user's: it keeps its points, values and looks, loses what said
    /// it was made (so the group made again neither replaces it nor makes its kind again), and its group remembers its kind.
    /// A group the user made left with one string is no group.
    /// </summary>
    public static List<string> Ungroup(ICommandContext ctx, IReadOnlyList<Entity> dims)
    {
        var o = new List<string>();
        var taking = dims.Select(d => d.Id).ToHashSet();
        foreach (var dim in dims)
        {
            if (GroupOf(dim) is null) continue;
            var others = Members(ctx.Model, dim).Where(x => !taking.Contains(x.Id)).ToList();
            var attrs = dim.CloneAttrs();
            if (IsGenerated(dim))
            {
                var kind = KindOf(attrs);
                foreach (var k in Generated) attrs.Remove(k);
                foreach (var x in others.Where(IsGenerated))
                {
                    var now = ctx.Model.Get(x.Id)!;
                    var xa = now.CloneAttrs();
                    var skip = Strings(xa[SkipKey]);
                    if (skip.Add(kind)) { xa[SkipKey] = Array(skip); ctx.Replace(now.With(attrs: xa)); }
                }
            }
            else attrs.Remove(GroupKey);
            ctx.Replace(dim.With(attrs: attrs));
            o.Add(dim.Id);
            if (others.Count == 1 && !IsGenerated(others[0]) && ctx.Model.Get(others[0].Id) is { } last)
            {
                var la = last.CloneAttrs();
                la.Remove(GroupKey);
                ctx.Replace(last.With(attrs: la));
            }
        }
        return o;
    }

    /// <summary>A generated string's point taken out (by what it held on): remembered, so the string made again leaves it out too.</summary>
    public static void TookOut(JsonObject attrs, DimEndRef? r)
    {
        if ((string?)attrs[GeneratorKey] is null || r == null) return;
        var out_ = Strings(attrs[OutKey]);
        if (out_.Add(DimensionSegments.RefKey(r))) attrs[OutKey] = Array(out_);
    }

    /// <summary>A generated string's point put back: no longer remembered as taken out.</summary>
    public static void PutBack(JsonObject attrs, DimEndRef? r)
    {
        if (r == null || attrs[OutKey] is not JsonArray) return;
        var out_ = Strings(attrs[OutKey]);
        if (!out_.Remove(DimensionSegments.RefKey(r))) return;
        if (out_.Count > 0) attrs[OutKey] = Array(out_); else attrs.Remove(OutKey);
    }

    static HashSet<string> Strings(JsonNode? n) => (n as JsonArray ?? []).Select(x => (string?)x).OfType<string>().ToHashSet(StringComparer.Ordinal);
    static JsonArray Array(IEnumerable<string> s) => new(s.Order(StringComparer.Ordinal).Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());

    // ------------------------------------------------------------ made again

    /// <summary>
    /// What the user did to the generated groups a run makes again, read before their strings go (<see cref="Of"/>), and given to
    /// the groups made in their place (<see cref="For"/>): the one facing the same way and measuring most of the same walls or rooms.
    /// </summary>
    public sealed class Regen
    {
        sealed record Old(string Id, Vec2 N, HashSet<string> Sources, Dictionary<string, double> Dist, HashSet<string> Skip, Dictionary<string, HashSet<string>> Out);

        readonly List<Old> olds = [];
        readonly HashSet<string> claimed = [];
        readonly string generator;
        readonly bool keepPlace;
        readonly JsonNode? settings;

        Regen(string generator, bool keepPlace, JsonNode? settings) => (this.generator, this.keepPlace, this.settings) = (generator, keepPlace, settings);

        /// <param name="keepPlace">Whether the strings made again stand where the old ones stood from what they measure (live); else where the rules say.</param>
        /// <param name="settings">The run's own rules, kept on the strings so a live run makes them by the same.</param>
        public static Regen Of(IEnumerable<Entity> strings, string generator, bool keepPlace, JsonNode? settings)
        {
            var r = new Regen(generator, keepPlace, settings is JsonObject { Count: > 0 } ? settings : null);
            foreach (var g in strings.Where(s => s.Str(GeneratorKey) == generator && GroupOf(s) != null).GroupBy(s => GroupOf(s)!))
            {
                var chains = Chains(g.ToList());
                if (chains.Count == 0) continue;
                var old = new Old(g.Key, chains[0].Lie.N, [], [], [], []);
                foreach (var c in chains)
                {
                    var kind = KindOf(c.Dim.Attrs);
                    old.Sources.UnionWith(Sources(c.Dim.Attrs));
                    old.Dist.TryAdd(kind, c.Lie.Offset);
                    old.Skip.UnionWith(Strings(c.Dim.Attrs[SkipKey]));
                    if (c.Dim.Attrs[OutKey] is JsonArray)
                    {
                        if (!old.Out.TryGetValue(kind, out var set)) old.Out[kind] = set = new HashSet<string>(StringComparer.Ordinal);
                        set.UnionWith(Strings(c.Dim.Attrs[OutKey]));
                    }
                }
                r.olds.Add(old);
            }
            return r;
        }

        /// <summary>The group a run makes facing <paramref name="n"/> (from what it measures to its lines) over <paramref name="sources"/>.</summary>
        public Target For(ICommandContext ctx, Vec2 n, IEnumerable<string> sources)
        {
            var src = sources.ToHashSet();
            var best = olds.Where(o => Vec2.Dot(o.N, n) >= Parallel && o.Sources.Overlaps(src)).MaxBy(o => o.Sources.Count(src.Contains));
            var id = best != null && claimed.Add(best.Id) ? best.Id : ctx.NewId();
            return new Target(this, id, n, best);
        }

        /// <summary>One group as it is made: its id, and what the user did to the one it replaces.</summary>
        public sealed class Target
        {
            readonly Regen regen;
            readonly Old? old;
            public string Id { get; }
            public Vec2 N { get; }

            internal Target(Regen regen, string id, Vec2 n, object? old) => (this.regen, Id, N, this.old) = (regen, id, n, (Old?)old);

            /// <summary>Whether the user took this kind of string out of the group.</summary>
            public bool Skips(string kind) => old?.Skip.Contains(kind) == true;

            /// <summary>The points of a string of <paramref name="kind"/> without those the user took out (two kept at least).</summary>
            public List<(Vec2 P, DimEndRef? Ref)> Filter(string kind, List<(Vec2 P, DimEndRef? Ref)> pts)
            {
                if (old == null || !old.Out.TryGetValue(kind, out var out_) || out_.Count == 0) return pts;
                var kept = pts.Where(p => p.Ref == null || !out_.Contains(DimensionSegments.RefKey(p.Ref))).ToList();
                return kept.Count >= 2 ? kept : pts;
            }

            /// <summary>A string of the group written: its group and what made it, what the user took out, and (live) its place.</summary>
            public void Finish(JsonObject attrs, string kind)
            {
                attrs[GroupKey] = Id;
                attrs[GeneratorKey] = regen.generator;
                if (regen.settings != null) attrs[RulesKey] = regen.settings.DeepClone();
                if (old == null) return;
                if (old.Skip.Count > 0) attrs[SkipKey] = Array(old.Skip);
                if (old.Out.TryGetValue(kind, out var out_) && out_.Count > 0) attrs[OutKey] = Array(out_);
                if (regen.keepPlace && old.Dist.TryGetValue(kind, out var dist) && LieOf(attrs, null, N) is { } lie && Math.Abs(dist - lie.Offset) > 1e-9)
                {
                    var at = Args.PointOf(attrs["at"]) + lie.N * (dist - lie.Offset);
                    attrs["at"] = new JsonArray(at.X, at.Y);
                }
            }
        }
    }

    // ------------------------------------------------------------ live (D4)

    /// <summary>The classes whose change makes the generated groups that measure them again.</summary>
    static readonly HashSet<string> Watched = [IfcClass.Wall, IfcClass.Column, IfcClass.Door, IfcClass.Window, IfcClass.OpeningElement, IfcClass.Space];

    /// <summary>
    /// The project's generated groups kept up to date (<c>liveGenerated</c>, off by default): after a command that changed walls,
    /// columns, openings or rooms, the groups that measure what it changed (their walls or rooms, or a point held on it) are made
    /// again in its undo step, and only those: one pass over the generated strings, one drawing per view touched, the exterior
    /// facades of the touched walls only (in sides mode the touched sides), the touched rooms only.
    /// </summary>
    public sealed class Live : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var changes = edit.EntityChanges;
            if (changes.Count == 0) return result;
            var m = ctx.Model;
            if (!DimensionRules.Live(m)) return result;
            // A room's finish laid, changed or taken off (forum topic 620): its room is touched, so strings to its finishes follow.
            var finishes = ctx.Services.All<IRoomFinishFaces>().ToList();
            var finished = new HashSet<string>();
            if (finishes.Count > 0)
                foreach (var ch in changes)
                    foreach (var e in new[] { ch.Before, ch.After })
                        if (e != null && !Watched.Contains(e.Class))
                            foreach (var f in finishes) finished.UnionWith(f.RoomsOf(m, e));
            if (finished.Count == 0 && !changes.Any(ch => (ch.After ?? ch.Before) is { } e && Watched.Contains(e.Class))) return result;
            var touched = new HashSet<string>(finished);
            var openings = new HashSet<string>();
            var lines = new List<(Vec2 A, Vec2 B)>();
            foreach (var ch in changes)
            {
                if ((ch.After ?? ch.Before) is not { } e || !Watched.Contains(e.Class)) continue;
                touched.Add(ch.Id);
                if (e.Class is IfcClass.Door or IfcClass.Window or IfcClass.OpeningElement)
                {
                    openings.Add(ch.Id);
                    if (ch.After != null && Dimensions.HostOf(m, ch.Id) is { } host) touched.Add(host.Id);
                }
                // Where the walls lay and lie: a room side along one is the room's (its strings do not name the wall they run along).
                foreach (var w in new[] { ch.Before, ch.After })
                    if (w is { Class: IfcClass.Wall } && w.Attrs["start"] is JsonArray && w.Attrs["end"] is JsonArray) lines.Add((Args.PointOf(w.Attrs["start"]), Args.PointOf(w.Attrs["end"])));
            }
            foreach (var id in touched.ToList())
                if (m.Get(id) is { Class: IfcClass.Wall } w && w.Attrs["start"] is JsonArray && w.Attrs["end"] is JsonArray) lines.Add((Args.PointOf(w.Attrs["start"]), Args.PointOf(w.Attrs["end"])));
            Regenerate(ctx, touched, openings, lines);
            return result;
        }
    }

    /// <summary>
    /// The generated groups that measure any of <paramref name="touched"/> made again where they stand (D4); how many strings were
    /// made. An exterior group is touched through its walls or a point held on a touched opening; a room group through its rooms, a
    /// point held on anything touched, or a side along one of the touched walls' <paramref name="lines"/>.
    /// </summary>
    public static int Regenerate(ICommandContext ctx, IReadOnlySet<string> touched, IReadOnlySet<string> openings, IReadOnlyList<(Vec2 A, Vec2 B)> lines)
    {
        var m = ctx.Model;
        var gens = m.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && IsGenerated(a)).ToList();
        if (gens.Count == 0) return 0;
        bool Along(Entity a)
        {
            if (lines.Count == 0 || LieOf(a.Attrs) is not { } lie) return false;
            foreach (var (p, q) in lines)
            {
                var d = q - p;
                if (d.Length < 1e-6 || Math.Abs(Vec2.Dot(d.Normalized(), lie.U)) < Parallel) continue;
                // The wall's axis within a metre of the side (half a thick wall and more), their extents overlapping.
                if (Math.Abs(Vec2.Dot(p, lie.N) - lie.Ref) > 1.0) continue;
                var (lo, hi) = (Math.Min(Vec2.Dot(p, lie.U), Vec2.Dot(q, lie.U)), Math.Max(Vec2.Dot(p, lie.U), Vec2.Dot(q, lie.U)));
                if (hi > lie.Lo + 1e-3 && lo < lie.Hi - 1e-3) return true;
            }
            return false;
        }
        bool Hit(Entity a) => Sources(a.Attrs).Any(touched.Contains) || (a.Str(GeneratorKey) == "room"
            ? Dimensions.Stations(a).Any(s => s.Ref != null && touched.Contains(s.Ref.Element)) || Along(a)
            : Dimensions.Stations(a).Any(s => s.Ref != null && openings.Contains(s.Ref.Element)));
        var hitGroups = gens.Where(Hit).Select(a => (View: a.Str("viewId"), Group: GroupOf(a) ?? a.Id, Gen: a.Str(GeneratorKey)!)).ToHashSet();
        if (hitGroups.Count == 0) return 0;
        var made = 0;
        // The session builds what the command changed once it is done: until then, those elements (and what is built from them, and
        // the rooms made again) are built here afresh, so the plan's cut has the new opening.
        var fresh = new HashSet<string>(touched);
        foreach (var id in touched) fresh.UnionWith(ctx.Query.DependentsOf(id));
        fresh.UnionWith(hitGroups.Where(h => h.Gen == "room").SelectMany(h => gens.Where(a => (GroupOf(a) ?? a.Id) == h.Group)).SelectMany(a => Sources(a.Attrs)));
        var query = new Fresh(ctx.Query, ctx.Model, ctx.Services, fresh);
        foreach (var byView in hitGroups.GroupBy(h => h.View))
        {
            if (byView.Key == null || Views.Find(m, byView.Key) is not { } view) continue;
            var mine = gens.Where(a => a.Str("viewId") == view.Id && m.Get(a.Id) != null).ToList();
            var groups = byView.Select(h => h.Group).ToHashSet();
            var (drawing, spec, _) = Views.Generate(query, view);
            if (drawing == null || spec == null) continue;
            var tolerance = Math.Max(0.01, 1.0 * (view.NumOrNull("scale") ?? 100) / 1000);

            // Exterior: by the rules each run had, the touched facades (in sides mode, the touched sides) made again.
            // A run kept to a plan region (decision 4783) is made again in it; its region gone, its strings stay as they are.
            static string RunKey(Entity a) => (a.Attrs[RulesKey]?.ToJsonString() ?? "") + "\u0001" + a.Str(PlanRegions.ScopeKey);
            foreach (var run in mine.Where(a => a.Str(GeneratorKey) == "exterior" && groups.Contains(GroupOf(a) ?? a.Id)).GroupBy(RunKey))
            {
                var settings = run.First().Attrs[RulesKey];
                PlanRegions.Scope? scope = null;
                if (run.First().Str(PlanRegions.ScopeKey) is { } rid)
                {
                    if (m.Get(rid) is not { } reg || !PlanRegions.Is(reg)) continue;
                    scope = PlanRegions.ScopeOf(m, rid, view);
                }
                var rules = DimensionRules.Exterior(m, settings);
                var dirs = run.Select(a => LieOf(a.Attrs)?.N).OfType<Vec2>().Aggregate(new List<Vec2>(), (l, n) => { if (!l.Any(x => Vec2.Dot(x, n) >= Parallel)) l.Add(n); return l; });
                var exterior = mine.Where(a => a.Str(GeneratorKey) == "exterior" && RunKey(a) == run.Key)
                    .Select(a => (Dim: a, N: LieOf(a.Attrs)?.N)).Where(x => x.N is { } n && dirs.Any(d => Vec2.Dot(d, n) >= Parallel)).ToList();
                var walls = new HashSet<string>();
                if (rules.AlignSides || rules.Has("building"))
                    foreach (var x in exterior) walls.UnionWith(Sources(x.Dim.Attrs));
                else
                {
                    // The touched facades' walls, and those of any string sharing a wall with them (a facade is made of all its walls).
                    foreach (var a in run) walls.UnionWith(Sources(a.Attrs));
                    var more = true;
                    while (more)
                    {
                        more = false;
                        foreach (var x in exterior)
                        {
                            var ws = Sources(x.Dim.Attrs).ToList();
                            if (ws.Any(walls.Contains) && !ws.All(walls.Contains)) { walls.UnionWith(ws); more = true; }
                        }
                    }
                }
                made += ExteriorDimensions.Add(ctx, view, walls.ToList(), rules, drawing, tolerance, dirs, keepPlace: true, settings: settings, scope: scope).Strings;
            }

            // Rooms: the touched rooms made again (with the rooms of the chains they are in).
            foreach (var run in mine.Where(a => a.Str(GeneratorKey) == "room" && groups.Contains(GroupOf(a) ?? a.Id)).GroupBy(a => a.Attrs[RulesKey]?.ToJsonString() ?? ""))
            {
                var settings = run.First().Attrs[RulesKey];
                var rooms = run.SelectMany(a => Sources(a.Attrs)).Distinct().Where(id => m.Get(id) is { Class: IfcClass.Space }).ToList();
                // A room gone: its strings go with it.
                foreach (var a in run) if (a.Str(RoomDimensions.RoomKey) is { } r && m.Get(r) == null && m.Get(a.Id) != null) ctx.Remove(a.Id);
                if (rooms.Count == 0) continue;
                Func<Vec2, Vec2, DimEndRef?> hold = (p, u) => Dimensions.Associate(m, spec.Kind, drawing, p, tolerance, u);
                made += RoomDimensions.Add(ctx, view, rooms, null, hold, drawing, DimensionRules.Rooms(m, settings), keepPlace: true, settings: settings, query: query).Strings;
            }
        }
        return made;
    }

    /// <summary>The session's queries, with the elements of <paramref name="ids"/> built afresh from the model as the command left it.</summary>
    sealed class Fresh(IQueryContext q, IModelView m, IServices services, IReadOnlySet<string> ids) : IQueryContext
    {
        readonly Dictionary<string, ElementGeometry?> built = [];
        public IModelView Model => q.Model;
        public IServices Services => q.Services;

        public ElementGeometry? Geometry(string entityId)
        {
            if (!ids.Contains(entityId)) return q.Geometry(entityId);
            if (built.TryGetValue(entityId, out var had)) return had;
            ElementGeometry? g = null;
            if (m.Get(entityId) is { } e && services.Get<IGeometryProducers>()?.Geometry(e.Class) is { } producer)
            {
                try
                {
                    g = producer(e, m, services);
                    if (g != null) foreach (var f in services.All<IGeometryFilter>()) g = f.Apply(e, g, m, services) ?? g;
                }
                catch (Exception) { g = null; }
            }
            return built[entityId] = g;
        }

        public IReadOnlyList<string> DependentsOf(string id) => q.DependentsOf(id);
        public IReadOnlyList<string> DependenciesOf(string id) => q.DependenciesOf(id);
        public ClassDescriptor? Describe(string ifcClass) => q.Describe(ifcClass);
        public string? Title => q.Title;
        public string? ProjectPath => q.ProjectPath;
    }
}
