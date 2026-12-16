using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// Adjust, the numeric finish of a space layout (docs/plan-space-layout.md §1.8, decision 3588, stage 3). Lapin's own code (MIT).
/// <para>
/// The layout's <b>topology</b> is kept: each storey's grid of cells and who owns each cell stay as drawn, only the grid's lines
/// move, in order, so who shares a segment with whom, through which role, is the same after. Lines carrying shell or structural
/// pieces stay on their axis (another axis only with <see cref="AdjustOptions.AllowAxisChange"/>; one on no axis goes to an
/// axis when it can, else stays on the module and is said); every other line goes onto the module (10 cm). Locked spaces' lines
/// stay; the stair's lines are one through the storeys it is on.
/// </para>
/// <para>
/// Each space's <b>net</b> area is worked out as <see cref="LayoutBuild"/> builds it: the cells' area less, along each boundary
/// piece, half its wall's thickness by role (open, glazed and railing sides none), with each corner's square given back (convex)
/// or taken (concave). The score adds, for each space, the square of its error to its target (a space with no target: its change),
/// its least width (its narrowest row or column run: an L's legs each count) under the minimum and the proportion of any of its
/// rectangles over the maximum of its function (<see cref="Defaults"/>, indicative), a room's widest wall with a circulation
/// space under a door's width (<see cref="AdjustOptions.Door"/>), the layout's requirements moving lines can meet (the
/// <c>need</c> lines, the targets' bands, the indicative minimums: LayoutAdjust.Needs.cs), and how far lines moved.
/// </para>
/// <para>
/// The search: each line's candidate places (axes, module positions within <see cref="AdjustOptions.MaxMove"/>), then coordinate
/// descent (each line to its best place, the others held) and pair moves (two neighbouring lines together: a space moved or grown
/// at once) until nothing improves. Deterministic: lines, candidates and ties always in the same order.
/// </para>
/// </summary>
public static partial class LayoutAdjust
{
    /// <summary>Indicative defaults by function: a space's least net width (m) and its largest long-to-short ratio. Not a norm: the programme's <c>width=</c> and <c>ratio=</c> or the options override them.</summary>
    public static readonly IReadOnlyDictionary<string, (double Width, double Ratio)> Defaults = new Dictionary<string, (double, double)>(StringComparer.OrdinalIgnoreCase)
    {
        ["Living"] = (3.0, 2.5), ["Kitchen"] = (2.1, 3.0), ["Dining"] = (2.7, 2.5), ["Bedroom"] = (2.4, 2.0),
        ["Bath"] = (1.5, 3.0), ["WC"] = (0.9, 3.5), ["Circulation"] = (1.0, 99), ["Storage"] = (0.8, 99),
        ["Office"] = (2.2, 2.5), ["Garage"] = (2.8, 3.0), ["Technical"] = (1.2, 4.0),
    };
    /// <summary>A room of no known function, the stair, an outdoor space (indicative).</summary>
    public static readonly (double Width, double Ratio) RoomDefault = (2.0, 3.0), StairDefault = (0.9, 99), OutdoorDefault = (1.2, 99);

    // The score's weights (per m² squared, per m squared): areas first, then widths, doors, proportions, then moving little.
    // A minimum (a width, a door) is nearly hard: a linear and a steep square term, so 10 cm short costs as much as several m² off target.
    const double WArea = 1.0, WKeep = 0.2, WKeepStair = 50, WWidth = 20, WWidth2 = 200, WRatio = 5, WDoor = 50, WDoor2 = 500,
        WMove = 0.02, WMoveLinear = 0.002, WOrder = 1e5;
    // A requirement (a need line) is nearly hard: missing it at all costs a step, then steeply by how far; a programme target's
    // 10 % band (its check) a smaller step; Lapin's indicative minimums a soft pull.
    const double WNeedFail = 40, WNeed = 100, WNeed2 = 1000, WBand = 8, WBandLinear = 10, WInd = 10, WInd2 = 50;
    static double Hard(double miss) => WNeedFail + WNeed * miss + WNeed2 * miss * miss;
    static double Proportion(double w, double h) => Math.Min(w, h) > 0.01 ? Math.Max(w, h) / Math.Min(w, h) : 99;
    const double OffAxis = 1.0, AxisChange = 0.5;

    /// <summary>A layout's text adjusted (never throws on a bad text: it says so).</summary>
    public static AdjustResult Run(string text, IReadOnlyDictionary<string, double>? inputs, AdjustOptions options)
    {
        var watch = Stopwatch.StartNew();
        var plan = LayoutPlan.Of(text, inputs);
        if (!plan.Ok) return AdjustResult.Failed(plan.Diagnostics.Where(d => d.Error).ToList());
        if (plan.Storeys.Count == 0) return AdjustResult.Failed([new LayoutDiagnostic(0, 1, "The layout has no storey.", true)]);
        var checksBefore = LayoutChecks.Of(plan, options.North, options.Thickness);
        var solver = new Solver(plan, options, checksBefore);
        solver.Solve();
        var newLayout = solver.Rewrite();
        var newText = LayoutText.Write(newLayout);
        var after = LayoutPlan.Of(newText, inputs);
        var same = after.Ok && Topology(plan).SequenceEqual(Topology(after));
        var checksAfter = after.Ok ? LayoutChecks.Of(after, options.North, options.Thickness) : [];
        var result = solver.Result(newText, same, checksBefore, checksAfter);
        watch.Stop();
        return result with { Ms = Math.Round(watch.Elapsed.TotalMilliseconds, 1) };
    }

    /// <summary>Who shares a segment with whom, through which role, per storey (sorted): what Adjust keeps.</summary>
    public static List<string> Topology(LayoutPlan plan)
    {
        string Name(int o) => o < 0 ? LayoutText.Outside : plan.Layout.Programme[o].Id;
        return plan.Storeys.SelectMany(s => s.Pieces.Select(p =>
        {
            var pair = new[] { Name(p.Low), Name(p.High) }.OrderBy(x => x, StringComparer.Ordinal);
            return $"{s.Name}|{string.Join("|", pair)}|{p.Role}";
        })).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    /// <summary>What a space is held to: its target, least width, largest ratio, locked.</summary>
    public static (double? Target, double Width, double Ratio, bool Locked) RulesOf(LayoutSpace sp, AdjustOptions o)
    {
        var d = sp.Kind == SpaceKinds.Stair ? StairDefault
            : sp.Kind == SpaceKinds.Outdoor ? OutdoorDefault
            : sp.Function is { Length: > 0 } f && Defaults.TryGetValue(f, out var x) ? x : RoomDefault;
        o.Spaces.TryGetValue(sp.Id, out var given);
        return (given?.Target ?? sp.Target, given?.MinWidth ?? sp.MinWidth ?? d.Width, given?.MaxRatio ?? sp.MaxRatio ?? d.Ratio,
            given?.Locked ?? (sp.Locked || o.Locked.Contains(sp.Id)));
    }

    static bool IsCirculation(LayoutSpace s) => s.Kind == SpaceKinds.Stair || string.Equals(s.Function, "Circulation", StringComparison.OrdinalIgnoreCase);

    // ─── The solver ──────────────────────────────────────────────────────

    /// <summary>A line of the grid (or lines tied together: the stair's through the storeys), with where it may go.</summary>
    sealed class Var
    {
        public readonly List<(int S, char D, int I)> Members = [];
        public long Orig;
        public long[] Cands = [];
        public double[] CandCost = [];
        public bool Axis, Fixed;
        public long Value;
        public readonly List<int> Terms = [];
    }

    abstract class Term
    {
        public int[] Vars = [];
        public abstract double Cost(Solver s);
    }

    /// <summary>
    /// A space on a storey: its cells, its boundary's unit edges with their walls' half thickness, its corners, its rectangles
    /// (each read for its proportion) and its row and column runs (each read for its width: an L's narrow leg too).
    /// </summary>
    sealed class SpaceTerm : Term
    {
        public int S, K;
        public required SpacePlan Plan;
        public double? Target;
        public double MinWidth, MaxRatio;
        public bool Locked;
        public bool Stair;
        public readonly List<(int I, int J)> Cells = [];
        /// <summary>Vertical: on x line <c>Line</c>, across y cells <c>A</c>; else on y line, across x cell A. <c>Low</c>: the space is west (south) of it.</summary>
        public readonly List<(bool Vertical, int Line, int A, double D, int Other, string Role, bool Low)> Units = [];
        public double Corners;
        public readonly List<(int I0, int I1, int J0, int J1, double DL, double DR, double DB, double DT)> Rects = [];
        /// <summary>A row run (cells A0..A1-1 on row <c>At</c>, between x lines A0 and A1) or a column run, with its ends' half thicknesses.</summary>
        public readonly List<(bool Row, int At, int A0, int A1, double D0, double D1)> Runs = [];
        /// <summary>The cells' bounding lines (the <c>ratio</c> need reads its proportion on them).</summary>
        public (int I0, int I1, int J0, int J1) Box;
        public double Net0;
        // What the requirements ask of it (stage 4's checks): a need's width, area, ratio, the programme target's band, the indicative minimums.
        public double? NeedWidth, NeedAreaMin, NeedAreaMax, NeedRatio, Band, IndWidth, IndArea;
        /// <summary>The check was met as drawn: kept nearly hard.</summary>
        public bool BandHeld, IndWidthHeld, IndAreaHeld;

        public double Net(Solver s)
        {
            var (X, Y) = (s.Xc[S], s.Yc[S]);
            double a = 0;
            foreach (var (i, j) in Cells) a += (double)(X[i + 1] - X[i]) * (Y[j + 1] - Y[j]) / 1e6;
            foreach (var u in Units)
                a -= u.D * (u.Vertical ? Y[u.A + 1] - Y[u.A] : X[u.A + 1] - X[u.A]) / 1000.0;
            return a + Corners;
        }

        /// <summary>Its narrowest net width: the least of its row and column runs, inside the walls (as the checks read it).</summary>
        public double Width(Solver s)
        {
            var (X, Y) = (s.Xc[S], s.Yc[S]);
            var w = double.MaxValue;
            foreach (var r in Runs)
                w = Math.Min(w, (r.Row ? X[r.A1] - X[r.A0] : Y[r.A1] - Y[r.A0]) / 1000.0 - r.D0 - r.D1);
            return w == double.MaxValue ? 0 : w;
        }

        /// <summary>Its largest proportion, long to short, over its rectangles (net).</summary>
        public double Ratio(Solver s)
        {
            var (X, Y) = (s.Xc[S], s.Yc[S]);
            double worst = 1;
            foreach (var r in Rects)
            {
                var (w, h) = ((X[r.I1] - X[r.I0]) / 1000.0 - r.DL - r.DR, (Y[r.J1] - Y[r.J0]) / 1000.0 - r.DB - r.DT);
                worst = Math.Max(worst, Proportion(w, h));
            }
            return worst;
        }

        /// <summary>The proportion of its bounding box on the lines (the <c>ratio</c> need's reading).</summary>
        public double BoxRatio(Solver s)
        {
            var (X, Y) = (s.Xc[S], s.Yc[S]);
            return Proportion((X[Box.I1] - X[Box.I0]) / 1000.0, (Y[Box.J1] - Y[Box.J0]) / 1000.0);
        }

        public override double Cost(Solver s)
        {
            if (Locked) return 0;
            var net = Net(s);
            var c = Target is { } t ? WArea * (net - t) * (net - t) : (Stair ? WKeepStair : WKeep) * (net - Net0) * (net - Net0);
            var lo = Width(s);
            if (lo < MinWidth) c += WWidth * (MinWidth - lo) + WWidth2 * (MinWidth - lo) * (MinWidth - lo);
            var ratio = Ratio(s);
            if (ratio > MaxRatio) c += WRatio * (ratio - MaxRatio) * (ratio - MaxRatio);
            // The requirements: a need nearly hard, the target's band and the indicative minimums softer.
            if (NeedWidth is { } nw && lo < nw - 1e-9) c += Hard(nw - lo);
            if (NeedAreaMin is { } amin && net < amin - 1e-9) c += Hard(amin - net);
            if (NeedAreaMax is { } amax && net > amax + 1e-9) c += Hard(net - amax);
            if (NeedRatio is { } nr && BoxRatio(s) is var br && br > nr + 1e-9) c += Hard(br - nr);
            if (Band is { } band && Plan.Space.Target is { } pt && Math.Abs(net - pt) > band + 1e-9)
                c += BandHeld ? Hard(Math.Abs(net - pt) - band) : WBand + WBandLinear * (Math.Abs(net - pt) - band);
            if (IndWidth is { } iw && lo < iw - 1e-9) c += IndWidthHeld ? Hard(iw - lo) : WInd * (iw - lo) + WInd2 * (iw - lo) * (iw - lo);
            if (IndArea is { } ia && net < ia - 1e-9) c += IndAreaHeld ? Hard(ia - net) : WInd * (ia - net);
            return c;
        }
    }

    /// <summary>A room's widest shared wall with a circulation space, against a door's width.</summary>
    sealed class DoorTerm : Term
    {
        public int S, Room;
        public readonly List<(int Other, List<(bool Vertical, int A)> Units)> Ways = [];
        public double Need, Ends;

        public double Clear(Solver s, out int other)
        {
            var (X, Y) = (s.Xc[S], s.Yc[S]);
            var best = double.NegativeInfinity;
            other = -1;
            foreach (var (o, units) in Ways)
            {
                double len = 0;
                foreach (var (v, a) in units) len += (v ? Y[a + 1] - Y[a] : X[a + 1] - X[a]) / 1000.0;
                if (len - Ends > best) { best = len - Ends; other = o; }
            }
            return best;
        }

        public override double Cost(Solver s)
        {
            var c = Clear(s, out _);
            return c < Need ? WDoor * (Need - c) + WDoor2 * (Need - c) * (Need - c) : 0;
        }
    }

    /// <summary>Two neighbouring lines of a storey kept in order, at least a module (or their drawn gap, if less) apart.</summary>
    sealed class OrderTerm : Term
    {
        public int S;
        public char D;
        public int I;
        public long MinGap;
        public override double Cost(Solver s)
        {
            var a = D == 'x' ? s.Xc[S] : s.Yc[S];
            var gap = a[I + 1] - a[I];
            return gap >= MinGap ? 0 : WOrder * (MinGap - gap) / 1000.0 + WOrder;
        }
    }

    sealed partial class Solver
    {
        readonly LayoutPlan _plan;
        readonly AdjustOptions _o;
        readonly List<Var> _vars = [];
        readonly List<Term> _terms = [];
        readonly double[] _termCost;
        readonly int[][] _xVar, _yVar;
        public readonly long[][] Xc, Yc;
        readonly List<SpaceTerm> _spaces = [];
        readonly List<DoorTerm> _doors = [];
        readonly List<string> _stairNotes = [];
        double _scoreBefore;
        readonly Dictionary<string, double> _thick;

        public Solver(LayoutPlan plan, AdjustOptions o, IReadOnlyList<LayoutCheck> checks)
        {
            _plan = plan;
            _o = o;
            _checksBefore = checks;
            _thick = o.Thickness;
            var n = plan.Storeys.Count;
            _xVar = new int[n][];
            _yVar = new int[n][];
            Xc = new long[n][];
            Yc = new long[n][];

            // The lines, each first its own; the stair's tied through the storeys.
            var uf = new List<int>();
            var key = new Dictionary<(int, char, int), int>();
            int Node(int s, char d, int i) { if (!key.TryGetValue((s, d, i), out var k)) { k = uf.Count; uf.Add(k); key[(s, d, i)] = k; } return k; }
            int Find(int k) { while (uf[k] != k) k = uf[k] = uf[uf[k]]; return k; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) uf[Math.Max(a, b)] = Math.Min(a, b); }
            for (var s = 0; s < n; s++)
            {
                var sp = plan.Storeys[s];
                for (var i = 0; i < sp.Xs.Length; i++) Node(s, 'x', i);
                for (var j = 0; j < sp.Ys.Length; j++) Node(s, 'y', j);
                Xc[s] = (long[])sp.Xs.Clone();
                Yc[s] = (long[])sp.Ys.Clone();
            }
            foreach (var stair in plan.Layout.Programme.Where(p => p.Kind == SpaceKinds.Stair))
            {
                int prev = -1;
                for (var s = 0; s < n; s++)
                {
                    var here = plan.Storeys[s].Spaces.FirstOrDefault(x => x.Space.Id == stair.Id);
                    if (here == null) continue;
                    if (prev >= 0)
                    {
                        var before = plan.Storeys[prev].Spaces.First(x => x.Space.Id == stair.Id);
                        if (!before.Rects.SequenceEqual(here.Rects))
                            _stairNotes.Add($"The stair „{stair.Id}” is not in the same place on {plan.Storeys[prev].Name} and {plan.Storeys[s].Name}: its lines are adjusted apart.");
                        else
                            foreach (var (x1, y1, x2, y2) in here.Rects)
                            {
                                foreach (var x in new[] { x1, x2 }) Union(Node(prev, 'x', Array.BinarySearch(plan.Storeys[prev].Xs, x)), Node(s, 'x', Array.BinarySearch(plan.Storeys[s].Xs, x)));
                                foreach (var y in new[] { y1, y2 }) Union(Node(prev, 'y', Array.BinarySearch(plan.Storeys[prev].Ys, y)), Node(s, 'y', Array.BinarySearch(plan.Storeys[s].Ys, y)));
                            }
                    }
                    prev = s;
                }
            }
            var classOf = new Dictionary<int, int>();
            foreach (var ((s, d, i), k) in key.OrderBy(kv => kv.Value))
            {
                var root = Find(k);
                if (!classOf.TryGetValue(root, out var v)) { v = _vars.Count; classOf[root] = v; _vars.Add(new Var()); }
                _vars[v].Members.Add((s, d, i));
            }
            for (var s = 0; s < n; s++)
            {
                _xVar[s] = new int[plan.Storeys[s].Xs.Length];
                _yVar[s] = new int[plan.Storeys[s].Ys.Length];
            }
            for (var v = 0; v < _vars.Count; v++)
                foreach (var (s, d, i) in _vars[v].Members)
                    (d == 'x' ? _xVar : _yVar)[s][i] = v;

            // The terms.
            for (var s = 0; s < n; s++) StoreyTerms(s);
            NeedTerms();
            foreach (var t in _spaces.Where(t => t.Locked))
                foreach (var u in t.Units) _vars[LineVar(t.S, u.Vertical, u.Line)].Fixed = true;

            // Lines the caller keeps (a shell's footprint and axes).
            if (_o.FixedLines.Count > 0)
                foreach (var v in _vars)
                    if (v.Members.Any(mb => _o.FixedLines.Contains((plan.Storeys[mb.S].Name, mb.D, (mb.D == 'x' ? plan.Storeys[mb.S].Xs : plan.Storeys[mb.S].Ys)[mb.I])))) v.Fixed = true;

            // Where each line may go.
            foreach (var v in _vars) Candidates(v);
            _termCost = new double[_terms.Count];
            for (var t = 0; t < _terms.Count; t++)
                foreach (var v in _terms[t].Vars.Distinct()) _vars[v].Terms.Add(t);

            foreach (var t in _spaces) t.Net0 = t.Net(this);
            _scoreBefore = Total();
            // Start each line on its nearest candidate (on an axis, on the module).
            foreach (var v in _vars)
            {
                var best = 0;
                for (var c = 1; c < v.Cands.Length; c++)
                    if (Math.Abs(v.Cands[c] - v.Orig) < Math.Abs(v.Cands[best] - v.Orig)) best = c;
                Set(v, v.Cands[best]);
            }
            for (var t = 0; t < _terms.Count; t++) _termCost[t] = _terms[t].Cost(this);
        }

        int LineVar(int s, bool vertical, int line) => vertical ? _xVar[s][line] : _yVar[s][line];

        void Set(Var v, long value)
        {
            v.Value = value;
            foreach (var (s, d, i) in v.Members) (d == 'x' ? Xc : Yc)[s][i] = value;
        }

        double Half(string role) => SegmentRoles.IsWall(role) || role == SegmentRoles.Glazed ? (_thick.TryGetValue(role, out var t) ? t : role == SegmentRoles.Glazed ? LayoutChecks.GlazedThickness : 0) / 2 : 0;

        void StoreyTerms(int s)
        {
            var sp = _plan.Storeys[s];
            var (X, Y) = (sp.Xs, sp.Ys);
            var (nx, ny) = (X.Length - 1, Y.Length - 1);
            int O(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny ? sp.Owner[i, j] : -1;
            // Each unit edge's role, from the storey's pieces (overrides included).
            var role = new Dictionary<(bool, int, int), string>();
            foreach (var p in sp.Pieces)
            {
                var line = Array.BinarySearch(p.Vertical ? X : Y, p.C);
                var along = p.Vertical ? Y : X;
                for (var a = Array.BinarySearch(along, p.From); a < along.Length - 1 && along[a] < p.To; a++) role[(p.Vertical, line, a)] = p.Role;
            }
            double D(bool v, int line, int a) => role.TryGetValue((v, line, a), out var r) ? Half(r) : 0;
            string RoleAt(bool v, int line, int a) => role.TryGetValue((v, line, a), out var r) ? r : SegmentRoles.None;

            foreach (var space in sp.Spaces)
            {
                var k = space.Index;
                var (target, width, ratio, locked) = RulesOf(space.Space, _o);
                var t = new SpaceTerm
                {
                    S = s, K = k, Plan = space, Target = target, MinWidth = width, MaxRatio = ratio, Locked = locked, Stair = space.Space.Kind == SpaceKinds.Stair,
                };
                var vars = new HashSet<int>();
                for (var i = 0; i < nx; i++)
                    for (var j = 0; j < ny; j++)
                        if (sp.Owner[i, j] == k)
                        {
                            t.Cells.Add((i, j));
                            vars.UnionWith([_xVar[s][i], _xVar[s][i + 1], _yVar[s][j], _yVar[s][j + 1]]);
                        }
                for (var i = 0; i <= nx; i++)
                    for (var j = 0; j < ny; j++)
                    {
                        var (w, e) = (O(i - 1, j), O(i, j));
                        if (w == e || (w != k && e != k)) continue;
                        t.Units.Add((true, i, j, D(true, i, j), w == k ? e : w, RoleAt(true, i, j), w == k));
                    }
                for (var j = 0; j <= ny; j++)
                    for (var i = 0; i < nx; i++)
                    {
                        var (so, no) = (O(i, j - 1), O(i, j));
                        if (so == no || (so != k && no != k)) continue;
                        t.Units.Add((false, j, i, D(false, j, i), so == k ? no : so, RoleAt(false, j, i), so == k));
                    }
                // Corners: at each grid point, one of four cells the space's (convex), three (concave), two across (two convex).
                for (var i = 0; i <= nx; i++)
                    for (var j = 0; j <= ny; j++)
                    {
                        var (sw, se, nw, ne) = (O(i - 1, j - 1) == k, O(i, j - 1) == k, O(i - 1, j) == k, O(i, j) == k);
                        var c = (sw ? 1 : 0) + (se ? 1 : 0) + (nw ? 1 : 0) + (ne ? 1 : 0);
                        // The half thicknesses of the edges meeting there: south (vertical line x_i, cell row j-1), north (row j), west (horizontal y_j, column i-1), east (column i).
                        var (dS, dN, dW, dE) = (D(true, i, j - 1), D(true, i, j), D(false, j, i - 1), D(false, j, i));
                        if (c == 1)
                        {
                            if (sw) t.Corners += dS * dW;
                            else if (se) t.Corners += dS * dE;
                            else if (nw) t.Corners += dN * dW;
                            else t.Corners += dN * dE;
                        }
                        else if (c == 3)
                        {
                            if (!sw) t.Corners -= dS * dW;
                            else if (!se) t.Corners -= dS * dE;
                            else if (!nw) t.Corners -= dN * dW;
                            else t.Corners -= dN * dE;
                        }
                        else if (c == 2 && sw == ne) t.Corners += sw ? dS * dW + dN * dE : dS * dE + dN * dW;
                    }
                // Its rectangles, for its proportion; each side's half thickness where it bounds the space.
                double Side(bool v, int line, int from, int to)
                {
                    double d = 0;
                    foreach (var u in t.Units) if (u.Vertical == v && u.Line == line && u.A >= from && u.A < to) d = Math.Max(d, u.D);
                    return d;
                }
                foreach (var rc in space.Rects)
                {
                    var (i0, i1, j0, j1) = (Array.BinarySearch(X, rc.X1), Array.BinarySearch(X, rc.X2), Array.BinarySearch(Y, rc.Y1), Array.BinarySearch(Y, rc.Y2));
                    t.Rects.Add((i0, i1, j0, j1, Side(true, i0, j0, j1), Side(true, i1, j0, j1), Side(false, j0, i0, i1), Side(false, j1, i0, i1)));
                }
                // Its row and column runs, for its width (each leg of an L or T read on its own).
                for (var j = 0; j < ny; j++)
                    for (var i = 0; i < nx; i++)
                    {
                        if (sp.Owner[i, j] != k) continue;
                        var i0 = i;
                        while (i < nx && sp.Owner[i, j] == k) i++;
                        t.Runs.Add((true, j, i0, i, D(true, i0, j), D(true, i, j)));
                        i--;
                    }
                for (var i = 0; i < nx; i++)
                    for (var j = 0; j < ny; j++)
                    {
                        if (sp.Owner[i, j] != k) continue;
                        var j0 = j;
                        while (j < ny && sp.Owner[i, j] == k) j++;
                        t.Runs.Add((false, i, j0, j, D(false, j0, i), D(false, j, i)));
                        j--;
                    }
                t.Box = (t.Cells.Min(c => c.I), t.Cells.Max(c => c.I) + 1, t.Cells.Min(c => c.J), t.Cells.Max(c => c.J) + 1);
                foreach (var u in t.Units) vars.UnionWith(u.Vertical ? [_xVar[s][u.Line], _yVar[s][u.A], _yVar[s][u.A + 1]] : [_yVar[s][u.Line], _xVar[s][u.A], _xVar[s][u.A + 1]]);
                t.Vars = [.. vars.OrderBy(x => x)];
                _spaces.Add(t);
                _terms.Add(t);
            }

            // Doors: each room (not a circulation space, not outdoor) touching circulation spaces through a wall keeps one wide enough.
            var prog = _plan.Layout.Programme;
            var access = _o.Access.Select(x => (x.A, x.B)).ToList();
            foreach (var t in _spaces.Where(x => x.S == s))
            {
                var me = t.Plan.Space;
                if (me.Kind == SpaceKinds.Outdoor) continue;
                var ways = t.Units.Where(u => u.Other >= 0 && u.D > 0 && SegmentRoles.IsWall(u.Role))
                    .Where(u => (!IsCirculation(me) && IsCirculation(prog[u.Other]) && prog[u.Other].Kind != SpaceKinds.Outdoor)
                        || access.Any(p => (p.A == me.Id && p.B == prog[u.Other].Id) || (p.B == me.Id && p.A == prog[u.Other].Id)))
                    .GroupBy(u => u.Other).OrderBy(g => g.Key).ToList();
                if (ways.Count == 0) continue;
                var door = new DoorTerm { S = s, Room = t.K, Need = _o.Door, Ends = 2 * Half(SegmentRoles.Partition) };
                var vars = new HashSet<int>();
                foreach (var g in ways)
                {
                    door.Ways.Add((g.Key, [.. g.Select(u => (u.Vertical, u.A))]));
                    foreach (var u in g) vars.UnionWith(u.Vertical ? [_yVar[s][u.A], _yVar[s][u.A + 1]] : [_xVar[s][u.A], _xVar[s][u.A + 1]]);
                }
                door.Vars = [.. vars.OrderBy(x => x)];
                _doors.Add(door);
                _terms.Add(door);
            }

            // Order.
            foreach (var (d, arr, map) in new[] { ('x', X, _xVar[s]), ('y', Y, _yVar[s]) })
                for (var i = 0; i + 1 < arr.Length; i++)
                    _terms.Add(new OrderTerm { S = s, D = d, I = i, MinGap = Math.Min(Math.Max(1, _plan.Layout.Module), arr[i + 1] - arr[i]), Vars = [map[i], map[i + 1]] });
        }

        /// <summary>Whether a line of the grid carries a shell or structural piece (it belongs on an axis).</summary>
        bool Bearing(int s, char d, int i)
        {
            var sp = _plan.Storeys[s];
            var c = (d == 'x' ? sp.Xs : sp.Ys)[i];
            return sp.Pieces.Any(p => p.Vertical == (d == 'x') && p.C == c && (p.Role is SegmentRoles.Shell or SegmentRoles.Structural));
        }

        void Candidates(Var v)
        {
            var (s0, d, i0) = v.Members[0];
            v.Orig = v.Value = (d == 'x' ? _plan.Storeys[s0].Xs : _plan.Storeys[s0].Ys)[i0];
            var axes = (d == 'x' ? _plan.AxesX : _plan.AxesY).Select(a => a.At).ToList();
            var onAxis = axes.Contains(v.Orig);
            v.Axis = v.Members.Any(m => Bearing(m.S, m.D, m.I));
            var max = Mm.Of(Math.Max(0, _o.MaxMove));
            var list = new List<(long At, double Cost)>();
            if (v.Fixed || (v.Axis && onAxis && !_o.AllowAxisChange)) list.Add((v.Orig, 0));
            else if (v.Axis)
            {
                var k = axes.IndexOf(v.Orig);
                foreach (var a in axes.Where(a => Math.Abs(a - v.Orig) <= Math.Max(max, 1)))
                    list.Add((a, onAxis ? AxisChange * Math.Abs(axes.IndexOf(a) - k) : 0));
                if (!onAxis) foreach (var m in Module(v.Orig, max)) if (!axes.Contains(m)) list.Add((m, OffAxis));
                if (onAxis && list.All(x => x.At != v.Orig)) list.Add((v.Orig, 0));
            }
            else
            {
                foreach (var m in Module(v.Orig, max)) list.Add((m, 0));
                foreach (var a in axes.Where(a => Math.Abs(a - v.Orig) <= max)) list.Add((a, 0));
            }
            if (list.Count == 0) list.Add((v.Orig, 0));
            var sorted = list.GroupBy(x => x.At).Select(g => (At: g.Key, Cost: g.Min(x => x.Cost))).OrderBy(x => x.At).ToList();
            v.Cands = [.. sorted.Select(x => x.At)];
            v.CandCost = [.. sorted.Select(x => x.Cost)];
            if (v.Cands.Length == 1) v.Fixed = true;
        }

        IEnumerable<long> Module(long at, long max)
        {
            var m = Math.Max(1, _plan.Layout.Module);
            var lo = (long)Math.Ceiling((at - max) / (double)m) * m;
            for (var x = lo; x <= at + max; x += m) yield return x;
        }

        double VarCost(Var v, long value)
        {
            var dm = (value - v.Orig) / 1000.0;
            var c = WMove * dm * dm + WMoveLinear * Math.Abs(dm);
            var k = Array.BinarySearch(v.Cands, value);
            return c + (k >= 0 ? v.CandCost[k] : v.Axis && !(v.Members[0].D == 'x' ? _plan.AxesX : _plan.AxesY).Any(a => a.At == value) ? OffAxis : 0);
        }

        double Total()
        {
            double c = 0;
            foreach (var t in _terms) c += t.Cost(this);
            foreach (var v in _vars) c += VarCost(v, v.Value);
            return c;
        }

        double Score()
        {
            double c = 0;
            for (var t = 0; t < _terms.Count; t++) c += _termCost[t];
            foreach (var v in _vars) c += VarCost(v, v.Value);
            return c;
        }

        readonly List<int> _touched = [];
        readonly HashSet<int> _seen = [];

        /// <summary>The change in score if these lines took these places (nothing kept); the affected terms' new costs left in <c>_trial</c>.</summary>
        double Try(ReadOnlySpan<int> vars, ReadOnlySpan<long> values, Dictionary<int, double> trial)
        {
            _touched.Clear();
            _seen.Clear();
            trial.Clear();
            double delta = 0;
            var old = new long[vars.Length];
            for (var q = 0; q < vars.Length; q++)
            {
                var v = _vars[vars[q]];
                old[q] = v.Value;
                delta += VarCost(v, values[q]) - VarCost(v, v.Value);
                Set(v, values[q]);
                foreach (var t in v.Terms) if (_seen.Add(t)) _touched.Add(t);
            }
            foreach (var t in _touched)
            {
                var c = _terms[t].Cost(this);
                trial[t] = c;
                delta += c - _termCost[t];
            }
            for (var q = vars.Length - 1; q >= 0; q--) Set(_vars[vars[q]], old[q]);
            return delta;
        }

        void Apply(ReadOnlySpan<int> vars, ReadOnlySpan<long> values, Dictionary<int, double> trial)
        {
            for (var q = 0; q < vars.Length; q++) Set(_vars[vars[q]], values[q]);
            foreach (var (t, c) in trial) _termCost[t] = c;
        }

        public int Rounds { get; private set; }

        public void Solve()
        {
            var trial = new Dictionary<int, double>();
            var best = new Dictionary<int, double>();
            var free = Enumerable.Range(0, _vars.Count).Where(v => !_vars[v].Fixed).ToList();
            // Pairs: neighbouring free lines of a storey, in order.
            var pairs = new List<(int, int)>();
            for (var s = 0; s < _plan.Storeys.Count; s++)
                foreach (var map in new[] { _xVar[s], _yVar[s] })
                    for (var i = 0; i + 1 < map.Length; i++)
                        if (!_vars[map[i]].Fixed && !_vars[map[i + 1]].Fixed && map[i] != map[i + 1]) pairs.Add((Math.Min(map[i], map[i + 1]), Math.Max(map[i], map[i + 1])));
            pairs = [.. pairs.Distinct().OrderBy(p => p.Item1).ThenBy(p => p.Item2)];
            const double Eps = 1e-9;
            for (Rounds = 0; Rounds < 40; Rounds++)
            {
                var improved = false;
                // Each line alone.
                for (var sweep = 0; sweep < 20; sweep++)
                {
                    var any = false;
                    foreach (var vi in free)
                    {
                        var v = _vars[vi];
                        var (bestDelta, bestAt) = (-Eps, v.Value);
                        foreach (var c in v.Cands)
                        {
                            if (c == v.Value) continue;
                            var d = Try([vi], [c], trial);
                            if (d < bestDelta - Eps || (Math.Abs(d - bestDelta) <= Eps && bestAt != v.Value && Math.Abs(c - v.Orig) < Math.Abs(bestAt - v.Orig)))
                            { (bestDelta, bestAt) = (d, c); best.Clear(); foreach (var kv in trial) best[kv.Key] = kv.Value; }
                        }
                        if (bestAt != v.Value) { Apply([vi], [bestAt], best); any = true; improved = true; }
                    }
                    if (!any) break;
                }
                // Two neighbouring lines together.
                foreach (var (a, b) in pairs)
                {
                    var (va, vb) = (_vars[a], _vars[b]);
                    var (bestDelta, ba, bb) = (-Eps, va.Value, vb.Value);
                    foreach (var ca in va.Cands)
                        foreach (var cb in vb.Cands)
                        {
                            if (ca == va.Value && cb == vb.Value) continue;
                            if (ca == va.Value || cb == vb.Value) continue;   // one line alone: the sweep's
                            var d = Try([a, b], [ca, cb], trial);
                            if (d < bestDelta - Eps) { (bestDelta, ba, bb) = (d, ca, cb); best.Clear(); foreach (var kv in trial) best[kv.Key] = kv.Value; }
                        }
                    if (ba != va.Value || bb != vb.Value) { Apply([a, b], [ba, bb], best); improved = true; }
                }
                if (!improved) break;
            }
        }

        // ─── The result ──────────────────────────────────────────────────

        /// <summary>The layout with its positions moved to the lines' new places: a position whose line did not move is kept as written.</summary>
        public Layout Rewrite()
        {
            var l = _plan.Layout;
            var storeys = new List<StoreyLayout>();
            foreach (var src in l.Storeys)
            {
                var s = _plan.Storeys.ToList().FindIndex(x => ReferenceEquals(x.Source, src));
                if (s < 0) { storeys.Add(src); continue; }
                var sp = _plan.Storeys[s];
                var mx = new Dictionary<long, long>();
                var my = new Dictionary<long, long>();
                for (var i = 0; i < sp.Xs.Length; i++) mx[sp.Xs[i]] = Xc[s][i];
                for (var j = 0; j < sp.Ys.Length; j++) my[sp.Ys[j]] = Yc[s][j];
                long New(char d, long v) => (d == 'x' ? mx : my).TryGetValue(v, out var n) ? n : v;
                Pos Re(Pos p, char d, long oldStart, long oldEnd, long newStart, long newEnd)
                {
                    if (_plan.EvalAt(p, d, oldStart, oldEnd) is not { } oldV) return p;
                    if (!(d == 'x' ? mx : my).TryGetValue(oldV, out var newV)) return p;
                    var kept = p.Relative switch
                    {
                        PosRelative.FromStart => newStart + (oldV - oldStart),
                        PosRelative.FromEnd => newEnd - (oldEnd - oldV),
                        _ => oldV,
                    };
                    return kept == newV ? p : _plan.PosOf(d, newV);
                }
                var oldRegion = _plan.RegionOf(src);
                var box = (_plan.AxesX.Count > 0 ? _plan.AxesX[0].At : 0, _plan.AxesX.Count > 0 ? _plan.AxesX[^1].At : 0, _plan.AxesY.Count > 0 ? _plan.AxesY[0].At : 0, _plan.AxesY.Count > 0 ? _plan.AxesY[^1].At : 0);
                Range2 ReRange(Range2 r, (long X1, long X2, long Y1, long Y2) o, (long X1, long X2, long Y1, long Y2) n) => new(
                    Re(r.X1, 'x', o.X1, o.X2, n.X1, n.X2), Re(r.X2, 'x', o.X1, o.X2, n.X1, n.X2),
                    Re(r.Y1, 'y', o.Y1, o.Y2, n.Y1, n.Y2), Re(r.Y2, 'y', o.Y1, o.Y2, n.Y1, n.Y2));
                var region = src.Region is { } rg ? ReRange(rg, box, box) : null;
                var o0 = oldRegion ?? (0L, 0L, 0L, 0L);
                var n0 = (New('x', o0.X1), New('x', o0.X2), New('y', o0.Y1), New('y', o0.Y2));
                CutNode ReTree(CutNode node, (long X1, long X2, long Y1, long Y2) o, (long X1, long X2, long Y1, long Y2) n)
                {
                    if (node is not CutSplit c) return node;
                    var x = c.Dir == 'x';
                    var (olo, ohi, nlo, nhi) = x ? (o.X1, o.X2, n.X1, n.X2) : (o.Y1, o.Y2, n.Y1, n.Y2);
                    var at = new List<Pos>();
                    var (ob, nb) = (new List<long> { olo }, new List<long> { nlo });
                    foreach (var p in c.At)
                    {
                        var ov = _plan.EvalAt(p, c.Dir, olo, ohi) ?? olo;
                        at.Add(Re(p, c.Dir, olo, ohi, nlo, nhi));
                        ob.Add(ov);
                        nb.Add(New(c.Dir, ov));
                    }
                    ob.Add(ohi);
                    nb.Add(nhi);
                    var parts = new List<CutNode>();
                    for (var k = 0; k < c.Parts.Count; k++)
                    {
                        var os = x ? (ob[k], ob[k + 1], o.Y1, o.Y2) : (o.X1, o.X2, ob[k], ob[k + 1]);
                        var ns = x ? (nb[k], nb[k + 1], n.Y1, n.Y2) : (n.X1, n.X2, nb[k], nb[k + 1]);
                        parts.Add(ReTree(c.Parts[k], os, ns));
                    }
                    return c with { At = at, Parts = parts };
                }
                var tree = src.Tree == null ? null : ReTree(src.Tree, o0, n0);
                var ops = src.Ops.Select(op => op switch
                {
                    BlockOp b => (StoreyOp)(b with { Range = ReRange(b.Range, o0, n0) }),
                    ClearOp c => c with { Range = ReRange(c.Range, o0, n0) },
                    EdgeLineOp e => e with
                    {
                        At = Re(e.At, e.Dir, e.Dir == 'x' ? o0.X1 : o0.Y1, e.Dir == 'x' ? o0.X2 : o0.Y2, e.Dir == 'x' ? n0.Item1 : n0.Item3, e.Dir == 'x' ? n0.Item2 : n0.Item4),
                        From = Re(e.From, e.Dir == 'x' ? 'y' : 'x', e.Dir == 'x' ? o0.Y1 : o0.X1, e.Dir == 'x' ? o0.Y2 : o0.X2, e.Dir == 'x' ? n0.Item3 : n0.Item1, e.Dir == 'x' ? n0.Item4 : n0.Item2),
                        To = Re(e.To, e.Dir == 'x' ? 'y' : 'x', e.Dir == 'x' ? o0.Y1 : o0.X1, e.Dir == 'x' ? o0.Y2 : o0.X2, e.Dir == 'x' ? n0.Item3 : n0.Item1, e.Dir == 'x' ? n0.Item4 : n0.Item2),
                    },
                    _ => op,
                }).ToList();
                storeys.Add(src with { Region = region, Tree = tree, Ops = ops });
            }
            return l with { Storeys = storeys };
        }

        static double R(double x, int d = 2) => Math.Round(x, d);
        static string F(double x) => x.ToString("0.00", CultureInfo.InvariantCulture);

        public AdjustResult Result(string text, bool sameTopology, IReadOnlyList<LayoutCheck> checksBefore, IReadOnlyList<LayoutCheck> checksAfter)
        {
            var reports = new List<AdjustSpace>();
            var unmet = new List<AdjustUnmet>();
            var prog = _plan.Layout.Programme;
            // "Before" with the drawn lines.
            var keep = _vars.Select(v => v.Value).ToArray();
            foreach (var v in _vars) Set(v, v.Orig);
            var before = _spaces.Select(t => (Net: t.Net(this), Width: t.Width(this), Ratio: t.Ratio(this))).ToList();
            var doorsBefore = _doors.Select(d => d.Clear(this, out _)).ToList();
            for (var v = 0; v < _vars.Count; v++) Set(_vars[v], keep[v]);
            for (var q = 0; q < _spaces.Count; q++)
            {
                var t = _spaces[q];
                var sp = t.Plan.Space;
                var storey = _plan.Storeys[t.S].Name;
                var net = t.Net(this);
                var (lo, ratio) = (t.Width(this), t.Ratio(this));
                reports.Add(new AdjustSpace(storey, sp.Id, sp.DisplayName, sp.Kind, sp.RoomFunction, t.Target, R(before[q].Net), R(net),
                    R(before[q].Width), R(lo), t.MinWidth, R(before[q].Ratio), R(ratio), t.MaxRatio, t.Locked));
                if (t.Locked) continue;
                if (t.Target is { } target && Math.Abs(net - target) > Math.Max(0.5, 0.05 * target))
                    unmet.Add(new AdjustUnmet(storey, sp.Id, "area", $"{sp.DisplayName} on {storey}: {F(net)} m² net for a target of {Num(target)} m² ({(net < target ? "short" : "over")} by {F(Math.Abs(net - target))} m²): {Why(t, net < target)}."));
                if (lo < t.MinWidth - 0.005)
                    unmet.Add(new AdjustUnmet(storey, sp.Id, "width", $"{sp.DisplayName} on {storey}: {F(lo)} m wide net at its narrowest{(t.Rects.Count > 1 ? " (its narrowest part)" : "")}, under the {Num(t.MinWidth)} m asked for {Asked(sp)}."));
                if (ratio > t.MaxRatio + 0.005)
                    unmet.Add(new AdjustUnmet(storey, sp.Id, "ratio", $"{sp.DisplayName} on {storey}: {F(ratio)} long to wide{(t.Rects.Count > 1 ? " (in one of its parts)" : "")}, over the {Num(t.MaxRatio)} asked for {Asked(sp)}."));
            }
            for (var q = 0; q < _doors.Count; q++)
            {
                var d = _doors[q];
                var clear = d.Clear(this, out var other);
                if (clear < d.Need - 0.005)
                {
                    var me = prog[d.Room];
                    var ways = string.Join(", ", d.Ways.Select(x => prog[x.Other].Id));
                    unmet.Add(new AdjustUnmet(_plan.Storeys[d.S].Name, me.Id, "door",
                        $"{me.DisplayName} on {_plan.Storeys[d.S].Name}: its widest wall with {ways} leaves {F(Math.Max(0, clear))} m clear, under a door's {Num(d.Need)} m."));
                }
            }
            foreach (var v in _vars.Where(v => v.Axis))
            {
                var axes = v.Members[0].D == 'x' ? _plan.AxesX : _plan.AxesY;
                if (axes.Any(a => a.At == v.Value)) continue;
                var (s, d, _) = v.Members[0];
                unmet.Add(new AdjustUnmet(_plan.Storeys[s].Name, null, "axis",
                    $"The shell or structural line at {d} = {Mm.Text(v.Value)} on {_plan.Storeys[s].Name} lies on no axis: no axis it could go to keeps the layout{(_o.AllowAxisChange ? "" : " (allowAxisChange lets it change axis)")}."));
            }
            foreach (var n in _stairNotes) unmet.Add(new AdjustUnmet(null, null, "stair", n));
            for (var s = 0; s < _plan.Storeys.Count; s++)
            {
                var ts = _spaces.Where(t => t.S == s && t.Target != null && !t.Locked).ToList();
                if (ts.Count < 2) continue;
                var (sumT, sumN) = (ts.Sum(t => t.Target!.Value), ts.Sum(t => t.Net(this)));
                if (Math.Abs(sumN - sumT) > Math.Max(1.0, 0.05 * sumT))
                    unmet.Add(new AdjustUnmet(_plan.Storeys[s].Name, null, "storey",
                        $"On {_plan.Storeys[s].Name} the targets add to {F(sumT)} m² and those spaces have {F(sumN)} m² net between the lines that hold them: {(sumN < sumT ? "the storey is too small for its programme" : "the storey has room to spare")}."));
            }
            var moved = new List<AdjustMove>();
            foreach (var v in _vars.Where(v => v.Value != v.Orig))
                foreach (var (s, d, _) in v.Members.OrderBy(m => m.S).ThenBy(m => m.D))
                    moved.Add(new AdjustMove(_plan.Storeys[s].Name, d, Mm.M(v.Orig), Mm.M(v.Value)));
            moved = [.. moved.Distinct().OrderBy(m => _plan.Storeys.ToList().FindIndex(x => x.Name == m.Storey)).ThenBy(m => m.Dir).ThenBy(m => m.From)];
            var checks = AdjustChecks.Compare(checksBefore, checksAfter);
            unmet.AddRange(NeedsUnmet(checks));
            return new AdjustResult(true, text, reports, unmet, moved, R(_scoreBefore, 4), R(Score(), 4), sameTopology, 0, Rounds, [], checks);
        }
        static string Num(double v) => LayoutText.Num(v);
        static string Asked(LayoutSpace sp) => sp.Kind == SpaceKinds.Stair ? "the stair" : sp.Kind == SpaceKinds.Outdoor ? "an outdoor space" : sp.Function is { Length: > 0 } f ? $"a {f.ToLowerInvariant()}" : "a room";

        /// <summary>Why a space stays short of (or over) its target: its lines held, or its neighbours' own needs.</summary>
        string Why(SpaceTerm t, bool grow)
        {
            var lines = t.Units.Select(u => LineVar(t.S, u.Vertical, u.Line)).Distinct().ToList();
            if (lines.All(v => _vars[v].Fixed))
                return "its walls are all held (on axes, by locked spaces or the stair)";
            var max = Mm.Of(_o.MaxMove);
            if (lines.Where(v => !_vars[v].Fixed).All(v => Math.Abs(_vars[v].Value - _vars[v].Orig) >= max - Math.Max(1, _plan.Layout.Module)))
                return $"its lines would move more than {Num(_o.MaxMove)} m (maxMove)";
            var neighbours = t.Units.Where(u => u.Other >= 0 && !_vars[LineVar(t.S, u.Vertical, u.Line)].Fixed).Select(u => _plan.Layout.Programme[u.Other].Id).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            return neighbours.Count == 0
                ? "the walls it could move are held (on axes or by locked spaces)"
                : $"{(grow ? "growing it would take from" : "shrinking it would give to")} {string.Join(", ", neighbours)}, further from their own targets, widths or doors";
        }
    }
}

/// <summary>What Adjust holds a layout to beyond its programme (decision 3588): the walls' thicknesses by role, axes, moves, doors, locks.</summary>
public sealed class AdjustOptions
{
    /// <summary>Each role's wall thickness (m), as <see cref="LayoutBuild"/> builds them and the checks count them (glazed 0.10 unless given).</summary>
    public Dictionary<string, double> Thickness { get; } = new(LayoutBuild.DefaultThickness) { [SegmentRoles.Glazed] = LayoutChecks.GlazedThickness };
    /// <summary>True north (degrees anticlockwise from +y), for the <c>facade</c> requirements; the query gives the project's.</summary>
    public double North { get; set; }
    /// <summary>Shell and structural lines may go to another axis.</summary>
    public bool AllowAxisChange { get; set; }
    /// <summary>How far a line may move (m).</summary>
    public double MaxMove { get; set; } = 1.5;
    /// <summary>The clear width a room keeps on a wall with a circulation space (m).</summary>
    public double Door { get; set; } = 0.90;
    /// <summary>Spaces whose lines stay.</summary>
    public HashSet<string> Locked { get; } = new(StringComparer.Ordinal);
    /// <summary>Per space: target, width, ratio, locked over the programme's.</summary>
    public Dictionary<string, SpaceRule> Spaces { get; } = new(StringComparer.Ordinal);
    /// <summary>Pairs of spaces that need a door between them, beyond rooms and circulation spaces.</summary>
    public List<(string A, string B)> Access { get; } = [];
    /// <summary>Lines that stay where they are: on a storey (its name in the text), across x or y, at a position (mm). A shell's footprint, its axes and its knives at a notebook's value (docs/plan-shell-volume.md, stage 3).</summary>
    public HashSet<(string Storey, char Dir, long At)> FixedLines { get; } = [];

    /// <summary>Options as the query takes them: <c>{types | thickness: {shell, structural, partition, glazed}, allowAxisChange, maxMove, door, locked: [id], spaces: {id: {target, width, ratio, locked}}, access: [[a, b] | "a|b"]}</c>; the build's rules give the thicknesses too.</summary>
    public static AdjustOptions From(JsonObject? o, JsonObject? rules, IModelView? model)
    {
        var x = new AdjustOptions();
        foreach (var src in new[] { rules?["types"], o?["types"], o?["thickness"] })
        {
            if (src is not JsonObject types) continue;
            foreach (var (role, spec) in types)
            {
                if (!SegmentRoles.All.Contains(role)) throw new CommandException($"„{role}” is not a role: {string.Join(", ", SegmentRoles.All)}.");
                var t = Json.Number(spec) ?? (spec is JsonObject so ? Json.Number(so["thickness"]) ?? Sum(so["layers"]) : null);
                if (t == null && spec is JsonValue v && v.TryGetValue<string>(out var named) && model != null)
                {
                    var type = model.Get(named) is { Class: IfcClass.WallType } byId ? byId : model.OfClass(IfcClass.WallType).FirstOrDefault(e => e.Name == named);
                    if (type != null) t = LayerSets.LayersOf(model, type.Id).Sum(l => l.Thickness);
                }
                if (t is { } th && th >= 0 && th < 3) x.Thickness[role] = th;
            }
        }
        if (o == null) return x;
        if (Json.Number(o["north"]) is { } north) x.North = north;
        if (o["allowAxisChange"] is JsonValue ac && ac.TryGetValue<bool>(out var b)) x.AllowAxisChange = b;
        if (Json.Number(o["maxMove"]) is { } mm && mm >= 0 && mm <= 20) x.MaxMove = mm;
        if (Json.Number(o["door"]) is { } door && door >= 0 && door <= 5) x.Door = door;
        if (o["locked"] is JsonArray locked) foreach (var l in locked) if ((string?)l is { } id) x.Locked.Add(id);
        if (o["spaces"] is JsonObject spaces)
            foreach (var (id, s) in spaces)
                if (s is JsonObject so)
                    x.Spaces[id] = new SpaceRule(Json.Number(so["target"]), Json.Number(so["width"]), Json.Number(so["ratio"]),
                        so["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var lb) ? lb : null);
        if (o["fixed"] is JsonArray fixedLines)
            foreach (var fl in fixedLines.OfType<JsonObject>())
                if ((string?)fl["storey"] is { } fs && (string?)fl["dir"] is "x" or "y" && Json.Number(fl["at"]) is { } fa) x.FixedLines.Add((fs, ((string)fl["dir"]!)[0], Mm.Of(fa)));
        if (o["access"] is JsonArray access)
            foreach (var a in access)
            {
                if (a is JsonArray pair && pair.Count == 2 && (string?)pair[0] is { } p0 && (string?)pair[1] is { } p1) x.Access.Add((p0, p1));
                else if ((string?)a is { } s && s.Split('|') is [var s0, var s1]) x.Access.Add((s0.Trim(), s1.Trim()));
            }
        return x;
    }

    static double? Sum(JsonNode? layers) => layers is JsonArray a ? a.Sum(l => Json.Number(l?["thickness"]) ?? 0) : null;
}

/// <summary>A space's own limits in the options (null: the programme's or the function's).</summary>
public sealed record SpaceRule(double? Target, double? MinWidth, double? MaxRatio, bool? Locked);

/// <summary>A space before and after: net areas, least widths, proportions, against what it is held to.</summary>
public sealed record AdjustSpace(string Storey, string Id, string Name, string Kind, string Function, double? Target, double Before, double After,
    double WidthBefore, double WidthAfter, double MinWidth, double RatioBefore, double RatioAfter, double MaxRatio, bool Locked);

/// <summary>What could not be met, and why: <c>area</c>, <c>width</c>, <c>ratio</c>, <c>door</c>, <c>axis</c>, <c>stair</c>, <c>storey</c>.</summary>
/// <c>cut</c> and <c>role</c>: a requirement (<see cref="Need"/>) that moving lines cannot meet (a different cut, another role on a side); <c>need</c>: one they could, held by the rest.
public sealed record AdjustUnmet(string? Storey, string? Space, string Kind, string Message, string? Need = null);

/// <summary>A line moved: on a storey, across x (a vertical line) or y, from and to (m).</summary>
public sealed record AdjustMove(string Storey, char Dir, double From, double To);

/// <summary>Adjust's proposal: the layout's text with its lines moved (not applied), each space's report, what was not met, the lines moved.</summary>
public sealed record AdjustResult(bool Ok, string? Text, IReadOnlyList<AdjustSpace> Spaces, IReadOnlyList<AdjustUnmet> Unmet, IReadOnlyList<AdjustMove> Moved,
    double ScoreBefore, double ScoreAfter, bool SameTopology, double Ms, int Rounds, IReadOnlyList<LayoutDiagnostic> Errors, AdjustChecks Checks)
{
    public static AdjustResult Failed(IReadOnlyList<LayoutDiagnostic> errors) => new(false, null, [], [], [], 0, 0, false, 0, 0, errors, AdjustChecks.None);

    /// <summary>What <c>architecture.adjustLayout</c> answers.</summary>
    public JsonObject ToJson() => new()
    {
        ["ok"] = Ok,
        ["errors"] = SpaceLayouts.Diagnostics(Errors),
        ["text"] = Text,
        ["spaces"] = new JsonArray([.. Spaces.Select(s => (JsonNode)new JsonObject
        {
            ["storey"] = s.Storey, ["id"] = s.Id, ["name"] = s.Name, ["kind"] = s.Kind, ["function"] = s.Function, ["target"] = s.Target,
            ["before"] = s.Before, ["after"] = s.After, ["width"] = new JsonObject { ["before"] = s.WidthBefore, ["after"] = s.WidthAfter, ["min"] = s.MinWidth },
            ["ratio"] = new JsonObject { ["before"] = s.RatioBefore, ["after"] = s.RatioAfter, ["max"] = s.MaxRatio }, ["locked"] = s.Locked,
        })]),
        ["unmet"] = new JsonArray([.. Unmet.Select(u => (JsonNode)new JsonObject { ["storey"] = u.Storey, ["space"] = u.Space, ["kind"] = u.Kind, ["message"] = u.Message, ["need"] = u.Need })]),
        ["moved"] = new JsonArray([.. Moved.Select(m => (JsonNode)new JsonObject { ["storey"] = m.Storey, ["dir"] = m.Dir.ToString(), ["from"] = m.From, ["to"] = m.To })]),
        ["score"] = new JsonObject { ["before"] = ScoreBefore, ["after"] = ScoreAfter },
        ["sameTopology"] = SameTopology,
        ["checks"] = Checks.ToJson(),
        ["ms"] = Ms,
    };
}
