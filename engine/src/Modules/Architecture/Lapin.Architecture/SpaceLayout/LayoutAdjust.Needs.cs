using System.Text.Json.Nodes;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// Adjust aimed at the layout's requirements (docs/plan-space-layout.md §1.8, stages 3–4): the <c>need</c> lines moving lines
/// can meet are terms of its score, measured as <see cref="LayoutChecks"/> measures them; those that need another topology are
/// said, never dropped. Lapin's own code (MIT).
/// <list type="bullet">
/// <item><c>a door b</c>: the longest side a shares with b (a wall, open or glazed) at least 0.90 m on the lines, and on a wall
/// the clear between the walls it meets (the <c>access</c> pairs' measure) aimed at too.</item>
/// <item><c>a ~ b</c> (of a role) where they already share a side: kept at least the module long, and not shrunk below a usable
/// length (0.90 m, or what was drawn when less).</item>
/// <item><c>a facade S</c> where a has an outside side that way: at least 0.90 m of it.</item>
/// <item><c>a over b</c> where they already overlap: the overlap kept.</item>
/// <item><c>a width w</c>, <c>a area lo..hi</c>, <c>a ratio r</c>: on the space's net width (its narrowest run), net area, the
/// proportion of its box on the lines.</item>
/// <item>A programme target's 10 % band (its check) and Lapin's indicative minimums per function (soft).</item>
/// </list>
/// What moving lines cannot change (<c>a !~ b</c> where they touch, <c>a ~ b</c> where they do not or not through that role, a
/// façade or a stacking the space does not have at all) is in <c>unmet</c> with why: it needs a different cut.
/// </summary>
public static partial class LayoutAdjust
{
    /// <summary>A length the requirements hold: the best of its groups (each a side's unit edges, with what a door's clear takes off it).</summary>
    sealed class LengthTerm : Term
    {
        public readonly List<(double Extra, List<(int S, bool V, int A)> Units)> Groups = [];
        /// <summary>The check's minimum (nearly hard), a door's clear aimed at, a softer usable length.</summary>
        public double Need, Soft;
        public bool Clear;
        /// <summary>Lengths added (a façade's sides) or the best side (a door, a side shared).</summary>
        public bool Sum;

        static double Len(Solver s, List<(int S, bool V, int A)> units)
        {
            double len = 0;
            foreach (var (st, v, a) in units) len += (v ? s.Yc[st][a + 1] - s.Yc[st][a] : s.Xc[st][a + 1] - s.Xc[st][a]) / 1000.0;
            return len;
        }

        public double Measure(Solver s, out double clear)
        {
            var best = double.NegativeInfinity;
            clear = double.NegativeInfinity;
            double total = 0;
            foreach (var (extra, units) in Groups)
            {
                var len = Len(s, units);
                total += len;
                best = Math.Max(best, len);
                clear = Math.Max(clear, len - extra);
            }
            if (Sum) clear = best = total;
            return best;
        }

        public override double Cost(Solver s)
        {
            var m = Measure(s, out var clear);
            double c = 0;
            if (m < Need - 1e-9) c += Hard(Need - m);
            if (Clear && clear < Need - 1e-9) c += WDoor * (Need - clear) + WDoor2 * (Need - clear) * (Need - clear);
            if (m < Soft - 1e-9) c += WInd * (Soft - m) + WInd2 * (Soft - m) * (Soft - m);
            return c;
        }
    }

    /// <summary>A space over one of others on the storey below, the overlap it had kept.</summary>
    sealed class OverTerm : Term
    {
        public int Up, Down;
        public readonly List<(int I0, int I1, int J0, int J1)> Rects = [];
        public readonly List<List<(int I0, int I1, int J0, int J1)>> Under = [];
        public double Keep;

        public double Overlap(Solver s)
        {
            var (X, Y, XD, YD) = (s.Xc[Up], s.Yc[Up], s.Xc[Down], s.Yc[Down]);
            double best = 0;
            foreach (var under in Under)
            {
                double sum = 0;
                foreach (var r in Rects)
                    foreach (var q in under)
                    {
                        var w = Math.Min(X[r.I1], XD[q.I1]) - Math.Max(X[r.I0], XD[q.I0]);
                        var h = Math.Min(Y[r.J1], YD[q.J1]) - Math.Max(Y[r.J0], YD[q.J0]);
                        if (w > 0 && h > 0) sum += (double)w * h / 1e6;
                    }
                best = Math.Max(best, sum);
            }
            return best;
        }

        public override double Cost(Solver s)
        {
            var ov = Overlap(s);
            return ov >= Keep - 1e-9 ? 0 : (ov <= 1e-6 ? WNeedFail : 0) + WNeed * (Keep - ov);
        }
    }

    sealed partial class Solver
    {
        readonly IReadOnlyList<LayoutCheck> _checksBefore;
        /// <summary>The requirements moving lines cannot meet: <c>cut</c> (who touches whom, a façade, a stacking) or <c>role</c> (a side's role), with why.</summary>
        readonly List<(LayoutNeed Need, string Kind, string Why, string? Space)> _topology = [];

        static readonly string[] DoorRoles = [SegmentRoles.Partition, SegmentRoles.Structural, SegmentRoles.Shell, SegmentRoles.Open, SegmentRoles.Glazed];

        string Id(int k) => k < 0 ? LayoutText.Outside : _plan.Layout.Programme[k].Id;

        /// <summary>A piece's unit edges (storey, vertical, index along).</summary>
        List<(int S, bool V, int A)> UnitsOf(int s, Piece p)
        {
            var sp = _plan.Storeys[s];
            var along = p.Vertical ? sp.Ys : sp.Xs;
            var o = new List<(int, bool, int)>();
            for (var a = Array.BinarySearch(along, p.From); a >= 0 && a < along.Length - 1 && along[a] < p.To; a++) o.Add((s, p.Vertical, a));
            return o;
        }

        static IEnumerable<Piece> Between(StoreyPlan s, int a, int b) => s.Pieces.Where(p => (p.Low == a && p.High == b) || (p.Low == b && p.High == a));

        void Add(Term t, IEnumerable<int> vars)
        {
            t.Vars = [.. vars.Distinct().OrderBy(x => x)];
            if (t.Vars.Length == 0) return;
            _terms.Add(t);
        }

        IEnumerable<int> AlongVars(IEnumerable<(int S, bool V, int A)> units) =>
            units.SelectMany(u => u.V ? new[] { _yVar[u.S][u.A], _yVar[u.S][u.A + 1] } : [_xVar[u.S][u.A], _xVar[u.S][u.A + 1]]);

        /// <summary>The requirements turned into terms (or said, when lines cannot meet them).</summary>
        void NeedTerms()
        {
            var l = _plan.Layout;
            var module = Math.Max(1, l.Module) / 1000.0;
            foreach (var n in l.Needs)
            {
                var a = LayoutChecks.Resolve(l, n.A).Where(k => k >= 0).ToList();
                var b = n.B is { } bn ? LayoutChecks.Resolve(l, bn) : [];
                if (a.Count == 0 || (n.B != null && b.Count == 0)) continue;   // the check says what is missing
                var mine = _spaces.Where(t => a.Contains(t.K)).ToList();
                switch (n.Kind)
                {
                    case NeedKinds.Width:
                        foreach (var t in mine) t.NeedWidth = Math.Max(t.NeedWidth ?? 0, n.Min ?? 0);
                        break;
                    case NeedKinds.Area:
                        foreach (var t in mine)
                        {
                            if (n.Min is { } lo) t.NeedAreaMin = Math.Max(t.NeedAreaMin ?? lo, lo);
                            if (n.Max is { } hi) t.NeedAreaMax = Math.Min(t.NeedAreaMax ?? hi, hi);
                        }
                        break;
                    case NeedKinds.Ratio:
                        foreach (var t in mine) if (n.Max is { } r) t.NeedRatio = Math.Min(t.NeedRatio ?? r, r);
                        break;
                    case NeedKinds.Door:
                        foreach (var k in a)
                        {
                            var term = new LengthTerm { Need = LayoutChecks.MinOpening, Clear = true };
                            for (var s = 0; s < _plan.Storeys.Count; s++)
                                foreach (var m in b.Where(m => m != k))
                                    foreach (var p in Between(_plan.Storeys[s], k, m).Where(p => DoorRoles.Contains(p.Role)))
                                        term.Groups.Add((SegmentRoles.IsWall(p.Role) ? 2 * Half(SegmentRoles.Partition) : 0, UnitsOf(s, p)));
                            if (term.Groups.Count == 0)
                            {
                                if (_spaces.Any(t => t.K == k))
                                    _topology.Add((n, "cut", $"{Id(k)} shares no wall or open side with {n.B}", Id(k)));
                                continue;
                            }
                            Add(term, AlongVars(term.Groups.SelectMany(g => g.Units)));
                        }
                        break;
                    case NeedKinds.Adjacent:
                        foreach (var k in a)
                        {
                            if (!_spaces.Any(t => t.K == k)) continue;
                            var touch = new List<(int S, int M, Piece P)>();
                            for (var s = 0; s < _plan.Storeys.Count; s++)
                                foreach (var m in b.Where(m => m != k))
                                    touch.AddRange(Between(_plan.Storeys[s], k, m).Select(p => (s, m, p)));
                            var good = n.Role == null ? touch : touch.Where(t => t.P.Role == n.Role).ToList();
                            if (touch.Count == 0)
                            {
                                var together = _plan.Storeys.Any(st => st.Spaces.Any(x => x.Index == k) && b.Any(m => m < 0 || st.Spaces.Any(x => x.Index == m)));
                                _topology.Add((n, "cut", $"{Id(k)} touches no {n.B}{(together ? "" : " (they are never on the same storey)")}", Id(k)));
                                continue;
                            }
                            if (good.Count == 0)
                            {
                                var t0 = touch.GroupBy(t => (t.S, t.M)).First();
                                _topology.Add((n, "role", $"{Id(k)} and {Id(t0.Key.M)} share a side, but {string.Join(", ", t0.Select(t => t.P.Role).Distinct())}: the line {_plan.Storeys[t0.Key.S].Name} edge {Id(k)}|{Id(t0.Key.M)}: {n.Role} makes it so", Id(k)));
                                continue;
                            }
                            var term = new LengthTerm { Need = module };
                            foreach (var g in good.GroupBy(t => (t.S, t.M)))
                                term.Groups.Add((0, [.. g.SelectMany(t => UnitsOf(t.S, t.P))]));
                            term.Soft = Math.Min(LayoutChecks.MinOpening, term.Measure(this, out _));
                            Add(term, AlongVars(term.Groups.SelectMany(g => g.Units)));
                        }
                        break;
                    case NeedKinds.Apart:
                        foreach (var k in a)
                            for (var s = 0; s < _plan.Storeys.Count; s++)
                                foreach (var m in b.Where(m => m != k))
                                    if (Between(_plan.Storeys[s], k, m).Any())
                                        _topology.Add((n, "cut", $"{Id(k)} and {Id(m)} share a side on {_plan.Storeys[s].Name}", Id(k)));
                        break;
                    case NeedKinds.Facade:
                        foreach (var k in a)
                        {
                            var units = _spaces.Where(t => t.K == k)
                                .SelectMany(t => t.Units.Where(u => (u.Other < 0 || l.Programme[u.Other].Kind == SpaceKinds.Outdoor)
                                        && LayoutChecks.Facing(n.Facades, LayoutChecks.OutwardBearing(u.Vertical, u.Low, _o.North)))
                                    .Select(u => (t.S, u.Vertical, u.A))).ToList();
                            if (units.Count == 0)
                            {
                                if (_spaces.Any(t => t.K == k))
                                    _topology.Add((n, "cut", $"{Id(k)} has no outside side facing {string.Join(",", n.Facades)}", Id(k)));
                                continue;
                            }
                            var term = new LengthTerm { Need = LayoutChecks.MinOpening, Sum = true };
                            term.Groups.Add((0, units));
                            Add(term, AlongVars(units));
                        }
                        break;
                    case NeedKinds.Over:
                        for (var s = 1; s < _plan.Storeys.Count; s++)
                            foreach (var k in a)
                            {
                                if (_spaces.FirstOrDefault(t => t.S == s && t.K == k) is not { } up) continue;
                                var term = new OverTerm { Up = s, Down = s - 1 };
                                term.Rects.AddRange(up.Rects.Select(r => (r.I0, r.I1, r.J0, r.J1)));
                                foreach (var down in _spaces.Where(t => t.S == s - 1 && b.Contains(t.K)))
                                    term.Under.Add([.. down.Rects.Select(r => (r.I0, r.I1, r.J0, r.J1))]);
                                term.Keep = Math.Min(1.0, term.Overlap(this));
                                if (term.Keep <= 1e-6)
                                {
                                    _topology.Add((n, "cut", term.Under.Count == 0
                                        ? $"there is no {n.B} on {_plan.Storeys[s - 1].Name}, under {Id(k)} on {_plan.Storeys[s].Name}"
                                        : $"{Id(k)} on {_plan.Storeys[s].Name} does not overlap any {n.B} on {_plan.Storeys[s - 1].Name}", Id(k)));
                                    continue;
                                }
                                Add(term, up.Rects.SelectMany(r => new[] { _xVar[s][r.I0], _xVar[s][r.I1], _yVar[s][r.J0], _yVar[s][r.J1] })
                                    .Concat(term.Under.SelectMany(u => u).SelectMany(r => new[] { _xVar[s - 1][r.I0], _xVar[s - 1][r.I1], _yVar[s - 1][r.J0], _yVar[s - 1][r.J1] })));
                            }
                        break;
                }
            }

            // The programme's targets (their check: within 10 %) and Lapin's indicative minimums where no need line speaks: a check
            // met as drawn is held nearly hard (Adjust must not break it), one missed is pulled toward (softly: a target's band, an
            // indicative minimum unless the space's own width= says less).
            bool Failed(string level, string kind, SpaceTerm t) => _checksBefore.Any(c => !c.Ok && c.Level == level && c.Kind == kind
                && c.Spaces.Contains(t.Plan.Space.Id) && c.Storeys.Contains(_plan.Storeys[t.S].Name));
            foreach (var t in _spaces)
            {
                var p = t.Plan.Space;
                if (p.Target is { } target)
                {
                    t.Band = LayoutChecks.TargetTolerance * target;
                    t.BandHeld = !Failed(LayoutChecks.LevelTarget, NeedKinds.Area, t);
                }
                if (p.Kind != SpaceKinds.Room || p.Function is not { } f || !LayoutChecks.IndicativeMinimum.TryGetValue(f, out var min)) continue;
                bool Said(string kind) => l.Needs.Any(n => n.Kind == kind && LayoutChecks.Resolve(l, n.A).Contains(t.K));
                var own = _o.Spaces.TryGetValue(p.Id, out var given) && given.MinWidth != null || p.MinWidth != null;
                if (min.Width > 0 && !Said(NeedKinds.Width))
                {
                    var missed = Failed(LayoutChecks.LevelIndicative, NeedKinds.Width, t);
                    if (!missed || !own) (t.IndWidth, t.IndWidthHeld) = (min.Width, !missed);
                }
                if (min.Area > 0 && p.Target == null && !Said(NeedKinds.Area))
                    (t.IndArea, t.IndAreaHeld) = (min.Area, !Failed(LayoutChecks.LevelIndicative, NeedKinds.Area, t));
            }
        }

        /// <summary>The requirements still failing after Adjust, each with why: a different cut, another role, or held by the rest.</summary>
        List<AdjustUnmet> NeedsUnmet(AdjustChecks checks)
        {
            var o = new List<AdjustUnmet>();
            foreach (var c in checks.StillFailing.Concat(checks.Broken).Where(c => c.Level == LayoutChecks.LevelNeed))
            {
                var n = _plan.Layout.Needs.FirstOrDefault(x => LayoutText.NeedText(x) == c.Need);
                var topo = n == null ? [] : _topology.Where(x => ReferenceEquals(x.Need, n)).ToList();
                var space = c.Spaces.FirstOrDefault();
                if (topo.Count > 0)
                {
                    var cut = topo.Any(x => x.Kind == "cut");
                    var whys = string.Join("; ", topo.Select(x => x.Why).Distinct());
                    o.Add(new AdjustUnmet(c.Storeys.FirstOrDefault(), topo[0].Space ?? space, cut ? "cut" : "role",
                        cut ? $"{c.Need}: needs a different cut ({whys}); moving lines keeps who touches whom." : $"{c.Need}: needs another role on the shared side ({whys}).", c.Need));
                    continue;
                }
                var held = c.Spaces.Count > 0 && _spaces.Where(t => c.Spaces.Contains(t.Plan.Space.Id)).All(t => t.Locked
                    || t.Units.All(u => _vars[LineVar(t.S, u.Vertical, u.Line)].Fixed));
                o.Add(new AdjustUnmet(c.Storeys.FirstOrDefault(), space, "need",
                    $"{c.Need}: {c.Why}; {(held ? "its walls are all held (on axes, by locked spaces or the stair)" : $"the lines cannot meet it within {LayoutText.Num(_o.MaxMove)} m (maxMove) without missing more elsewhere")}.", c.Need));
            }
            return o;
        }
    }
}

/// <summary>
/// The layout's checks (<see cref="LayoutChecks"/>) before and after Adjust: what the proposal fixes, what still fails, and what it
/// would break (a check met before and missed after: Adjust's score holds them, so this should stay empty).
/// </summary>
public sealed record AdjustChecks(IReadOnlyList<LayoutCheck> Before, IReadOnlyList<LayoutCheck> After, IReadOnlyList<LayoutCheck> Fixed,
    IReadOnlyList<LayoutCheck> StillFailing, IReadOnlyList<LayoutCheck> Broken)
{
    public static readonly AdjustChecks None = new([], [], [], [], []);

    /// <summary>A check found again after: its level and text (the proposal's text is written again, so its lines may move; an indicative minimum is listed only while missed).</summary>
    static string Key(LayoutCheck c) => $"{c.Level}|{c.Need}";

    public static AdjustChecks Compare(IReadOnlyList<LayoutCheck> before, IReadOnlyList<LayoutCheck> after)
    {
        var b = before.GroupBy(Key).ToDictionary(g => g.Key, g => g.First());
        var a = after.GroupBy(Key).ToDictionary(g => g.Key, g => g.First());
        var fixedOnes = new List<LayoutCheck>();
        var still = new List<LayoutCheck>();
        foreach (var c in before.Where(c => !c.Ok))
        {
            if (a.TryGetValue(Key(c), out var x) && !x.Ok) still.Add(x);
            else fixedOnes.Add(x ?? c with { Ok = true, Why = "met" });
        }
        var broken = after.Where(c => !c.Ok && !(b.TryGetValue(Key(c), out var x) && !x.Ok)).ToList();
        return new AdjustChecks(before, after, fixedOnes.DistinctBy(Key).ToList(), still.DistinctBy(Key).ToList(), broken.DistinctBy(Key).ToList());
    }

    /// <summary>{before: {passed, failed}, after: {passed, failed}, fixed, stillFailing, broken}, each check as <c>readLayout</c> gives it.</summary>
    public JsonObject ToJson()
    {
        static JsonObject Count(IReadOnlyList<LayoutCheck> l) => new() { ["passed"] = l.Count(c => c.Ok), ["failed"] = l.Count(c => !c.Ok) };
        static JsonArray List(IEnumerable<LayoutCheck> l) => new([.. l.Select(c => (JsonNode)SpaceLayouts.CheckJson(c))]);
        return new JsonObject
        {
            ["before"] = Count(Before), ["after"] = Count(After),
            ["fixed"] = List(Fixed), ["stillFailing"] = List(StillFailing), ["broken"] = List(Broken),
        };
    }
}
