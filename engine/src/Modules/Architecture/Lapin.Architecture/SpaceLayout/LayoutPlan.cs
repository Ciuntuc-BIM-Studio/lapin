using System.Globalization;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>A point of the layout, in millimetres.</summary>
public readonly record struct Pt(long X, long Y);

/// <summary>A closed loop of a region's boundary, the region on its left: counter-clockwise round the outside, clockwise round a hole.</summary>
public sealed record Loop(IReadOnlyList<Pt> Points)
{
    /// <summary>Twice the signed area in mm² (positive counter-clockwise).</summary>
    public double SignedArea2
    {
        get
        {
            double s = 0;
            for (var i = 0; i < Points.Count; i++)
            {
                var (a, b) = (Points[i], Points[(i + 1) % Points.Count]);
                s += (double)a.X * b.Y - (double)b.X * a.Y;
            }
            return s;
        }
    }
    /// <summary>Its area in m², signed (a hole's negative).</summary>
    public double Area => SignedArea2 / 2e6;
    public bool Hole => SignedArea2 < 0;
}

/// <summary>
/// A piece of boundary between two cells' owners on one line (decision 3582): vertical (x = <see cref="C"/>, from y = From to
/// y = To) or horizontal; <see cref="Low"/> the owner west or south of it, <see cref="High"/> east or north (indices into the
/// programme, -1 outside), with its role.
/// </summary>
public sealed record Piece(bool Vertical, long C, long From, long To, int Low, int High, string Role, bool Override);

/// <summary>
/// A run of pieces on one line with one role, end to end (a wall, a curtain wall, a railing, a room separation line), from
/// <see cref="A"/> to <see cref="B"/>: a shell run with the building on its left (its exterior to the right, as Lapin's walls
/// have it). <see cref="Key"/> names it by the spaces it lies between, so a rebuild finds it again after a cut moved.
/// </summary>
public sealed record Run(bool Vertical, long C, long From, long To, string Role, Pt A, Pt B, IReadOnlyList<Piece> Pieces, string Key)
{
    public double Length => Mm.M(To - From);
}

/// <summary>A space on a storey: its cells as rectangles (x1, y1, x2, y2 in mm), its outline's loops, its area (m², on the layout's lines) and a point well inside it.</summary>
public sealed record SpacePlan(LayoutSpace Space, int Index, IReadOnlyList<(long X1, long Y1, long X2, long Y2)> Rects, IReadOnlyList<Loop> Outline, double Area, Pt Seed, bool Connected);

/// <summary>The silhouette of a storey (decision 3584): the union of its rooms' cells (outdoor spaces left out), as loops; where interior lines meet it.</summary>
public sealed record Silhouette(IReadOnlyList<Loop> Loops, double Area, IReadOnlyList<Pt> Tees);

/// <summary>A storey against the one below (decision 3584): the parts of the one below it leaves uncovered (terraces or flat roofs proposed) and its parts beyond it (cantilevers).</summary>
public sealed record StoreyComparison(string Below, IReadOnlyList<(Loop Loop, IReadOnlyList<string> Outdoor)> Terraces, IReadOnlyList<Loop> Cantilevers);

/// <summary>One storey worked out: its grid of cells, its spaces, pieces, runs, silhouette and its comparison with the storey below.</summary>
public sealed class StoreyPlan
{
    public required StoreyLayout Source { get; init; }
    public string Name => Source.Name;
    public required long[] Xs { get; init; }
    public required long[] Ys { get; init; }
    /// <summary>Each cell's owner (programme index, -1 empty), [column, row].</summary>
    public required int[,] Owner { get; init; }
    public required IReadOnlyList<SpacePlan> Spaces { get; init; }
    public required IReadOnlyList<Piece> Pieces { get; init; }
    public required IReadOnlyList<Run> Runs { get; init; }
    public required Silhouette Silhouette { get; init; }
    public StoreyComparison? Comparison { get; set; }
    /// <summary>The storey worked out as polygons (it has a polygon block, <see cref="ShapeOp"/>); null on the grid.</summary>
    public StoreyShape? Shape { get; init; }
    public double RoomArea => Spaces.Where(s => SpaceKinds.Inside(s.Space.Kind)).Sum(s => s.Area);
    public double OutdoorArea => Spaces.Where(s => !SpaceKinds.Inside(s.Space.Kind)).Sum(s => s.Area);

    /// <summary>The owner of the cell holding a point (mm), -1 outside the grid.</summary>
    public int OwnerAt(double x, double y)
    {
        if (Shape != null) return Shape.OwnerAt(new Lapin.Geometry.Vec2(x / 1000.0, y / 1000.0));
        var i = Find(Xs, x);
        var j = Find(Ys, y);
        return i < 0 || j < 0 ? -1 : Owner[i, j];
    }

    static int Find(long[] cuts, double v)
    {
        if (cuts.Length < 2 || v <= cuts[0] || v >= cuts[^1]) return -1;
        var lo = 0;
        var hi = cuts.Length - 1;
        while (hi - lo > 1) { var mid = (lo + hi) / 2; if (cuts[mid] <= v) lo = mid; else hi = mid; }
        return lo;
    }
}

/// <summary>
/// A layout worked out (docs/plan-space-layout.md, stage 1): the axes placed (with the notebook's values), each storey's cells
/// painted from its cut tree and blocks, the boundaries between them cut into pieces with their roles (default from code: on
/// the silhouette → shell, on an axis → structural, else → partition; overridden by the edge statements), joined into runs,
/// the silhouette, and each storey compared with the one below. Pure: no model.
/// </summary>
public sealed partial class LayoutPlan
{
    public Layout Layout { get; }
    public IReadOnlyDictionary<string, double> Inputs { get; }
    public IReadOnlyList<(string Name, long At)> AxesX { get; }
    public IReadOnlyList<(string Name, long At)> AxesY { get; }
    public IReadOnlyList<StoreyPlan> Storeys { get; }
    public IReadOnlyList<LayoutDiagnostic> Diagnostics { get; }
    public bool Ok => !Diagnostics.Any(d => d.Error);

    readonly List<LayoutDiagnostic> _diags;

    LayoutPlan(Layout layout, IReadOnlyDictionary<string, double> inputs)
    {
        Layout = layout;
        Inputs = inputs;
        _diags = [.. layout.Diagnostics];
        AxesX = layout.Ok ? Axes(layout.AxesX, 'x') : [];
        AxesY = layout.Ok ? Axes(layout.AxesY, 'y') : [];
        var storeys = new List<StoreyPlan>();
        if (_diags.All(d => !d.Error))
            foreach (var s in layout.Storeys)
                if (Storey(s) is { } sp) storeys.Add(sp);
        Storeys = storeys;
        if (_diags.All(d => !d.Error))
        {
            for (var i = 1; i < storeys.Count; i++) storeys[i].Comparison = Compare(storeys[i - 1], storeys[i]);
            Checks();
        }
        Diagnostics = _diags;
    }

    /// <summary>The layout worked out with the notebook's values (<paramref name="inputs"/>: names → numbers in SI).</summary>
    public static LayoutPlan Of(Layout layout, IReadOnlyDictionary<string, double>? inputs = null) =>
        new(layout, inputs ?? new Dictionary<string, double>());

    /// <summary>The text read and worked out.</summary>
    public static LayoutPlan Of(string text, IReadOnlyDictionary<string, double>? inputs = null) => Of(LayoutText.Parse(text), inputs);

    void Err(int line, string m) => _diags.Add(new(line, 1, m, true));
    void Warn(int line, string m) => _diags.Add(new(line, 1, m, false));

    // ─── Positions ───────────────────────────────────────────────────────

    List<(string Name, long At)> Axes(IReadOnlyList<LayoutAxis> given, char dir)
    {
        var o = new List<(string Name, long At)>();
        foreach (var a in given)
        {
            var prev = o.Count > 0 ? o[^1].At : 0;
            // In an axis line a number is metres (B=+3 is 3 m after A, whatever axis 3 is); a name may be an axis before it.
            if (Eval(a.Expr, dir, prev, prev, false, a.Line, o, numbersAreAxes: false) is not { } at) continue;
            if (o.Any(x => x.At == at)) { Err(a.Line, $"The axes {o.First(x => x.At == at).Name} and {a.Name} on {dir} are at the same place."); continue; }
            o.Add((a.Name, at));
        }
        return [.. o.OrderBy(x => x.At)];
    }

    IReadOnlyList<(string Name, long At)> AxesOf(char dir) => dir == 'x' ? AxesX : AxesY;

    /// <summary>A position in mm: axes exact, metres snapped to the module (when <paramref name="snap"/>), relative ones from the part's start or end.</summary>
    long? Eval(Pos p, char dir, long start, long end, bool snap, int line, IReadOnlyList<(string Name, long At)>? axes = null, bool numbersAreAxes = true)
    {
        axes ??= AxesOf(dir);
        long axisMm = 0;
        double metres = 0;
        foreach (var t in p.Terms)
        {
            var sign = t.Negative ? -1 : 1;
            (string Name, long At)? axis = null;
            double product = 1;
            foreach (var f in t.Factors)
            {
                var hit = (f.Number != null && !numbersAreAxes ? [] : axes).Where(a => a.Name == f.Text).Select(a => ((string, long)?)a).FirstOrDefault();
                if (hit != null)
                {
                    if (axis != null || t.Factors.Count > 1) { Err(line, $"„{p}”: an axis ({f.Text}) is added or taken away, not multiplied."); return null; }
                    axis = hit;
                    continue;
                }
                if (f.Number is { } n) { product *= n; continue; }
                if (f.Name is { } name && Inputs.TryGetValue(name, out var v)) { product *= v; continue; }
                var known = axes.Count > 0 ? $"an axis on {dir} ({string.Join(", ", axes.Select(a => a.Name))})" : $"an axis on {dir} (there are none)";
                Err(line, $"„{f.Text}” in „{p}” is neither {known} nor a value from the notebook.");
                return null;
            }
            if (axis is { } ax) axisMm += sign * ax.At;
            else metres += sign * product;
        }
        var m = Mm.Of(metres);
        var module = Layout.Module;
        if (snap && module > 1) m = (long)Math.Round(m / (double)module, MidpointRounding.AwayFromZero) * module;
        var v2 = axisMm + m;
        return p.Relative switch
        {
            PosRelative.FromStart => start + v2,
            PosRelative.FromEnd => end - v2,
            _ => v2,
        };
    }

    /// <summary>A position worked out as a storey's statements are (snapped to the module, relative to the part from <paramref name="start"/> to <paramref name="end"/>): what Adjust maps to its moved lines.</summary>
    internal long? EvalAt(Pos p, char dir, long start, long end) => Eval(p, dir, start, end, true, 0);

    /// <summary>A storey's region as its statements see it (its own, else the axes' extent); null when it has none.</summary>
    internal (long X1, long X2, long Y1, long Y2)? RegionOf(StoreyLayout s)
    {
        if (s.Region is { } r)
        {
            var box = (AxesX.Count > 0 ? AxesX[0].At : 0, AxesX.Count > 0 ? AxesX[^1].At : 0, AxesY.Count > 0 ? AxesY[0].At : 0, AxesY.Count > 0 ? AxesY[^1].At : 0);
            return Rect(r, box, s.Line);
        }
        return AxesX.Count >= 2 && AxesY.Count >= 2 ? (AxesX[0].At, AxesX[^1].At, AxesY[0].At, AxesY[^1].At) : null;
    }

    /// <summary>A coordinate as the text writes it: an axis's name where one lies there, else metres (never a text that reads as an axis).</summary>
    public Pos PosOf(char dir, long mm)
    {
        var axes = AxesOf(dir);
        foreach (var a in axes) if (a.At == mm) return new Pos(PosRelative.None, [new PosTerm(false, [new PosFactor(null, a.Name, a.Name)])]);
        var text = Mm.Text(Math.Abs(mm));
        if (axes.Any(a => a.Name == text)) text += text.Contains('.') ? "0" : ".0";
        return new Pos(PosRelative.None, [new PosTerm(mm < 0, [new PosFactor(Math.Abs(mm) / 1000.0, null, text)])]);
    }

    // ─── A storey ────────────────────────────────────────────────────────

    (long X1, long X2, long Y1, long Y2)? Rect(Range2 r, (long X1, long X2, long Y1, long Y2) part, int line)
    {
        var x1 = Eval(r.X1, 'x', part.X1, part.X2, true, line);
        var x2 = Eval(r.X2, 'x', part.X1, part.X2, true, line);
        var y1 = Eval(r.Y1, 'y', part.Y1, part.Y2, true, line);
        var y2 = Eval(r.Y2, 'y', part.Y1, part.Y2, true, line);
        if (x1 == null || x2 == null || y1 == null || y2 == null) return null;
        var (a, b) = (Math.Min(x1.Value, x2.Value), Math.Max(x1.Value, x2.Value));
        var (c, d) = (Math.Min(y1.Value, y2.Value), Math.Max(y1.Value, y2.Value));
        if (a == b || c == d) { Err(line, $"The rectangle {LayoutText.Range(r)} has no area."); return null; }
        return (a, b, c, d);
    }

    StoreyPlan? Storey(StoreyLayout s)
    {
        var errors = _diags.Count(d => d.Error);
        var index = Layout.Programme.Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        (long X1, long X2, long Y1, long Y2)? region = null;
        if (s.Region is { } r)
        {
            var axesBox = (AxesX.Count > 0 ? AxesX[0].At : 0, AxesX.Count > 0 ? AxesX[^1].At : 0, AxesY.Count > 0 ? AxesY[0].At : 0, AxesY.Count > 0 ? AxesY[^1].At : 0);
            region = Rect(r, axesBox, s.Line);
        }
        else if (AxesX.Count >= 2 && AxesY.Count >= 2) region = (AxesX[0].At, AxesX[^1].At, AxesY[0].At, AxesY[^1].At);
        if (s.Tree != null && region == null)
        {
            if (s.Region == null) Err(s.Line, $"The storey {s.Name} has a cut tree but no region: give two axes or more on x and on y, or its region ({s.Name} (0..10, 0..8): …).");
            return null;
        }
        var paint = new List<(int Owner, long X1, long Y1, long X2, long Y2)>();
        if (s.Tree != null) Cut(s.Tree, region!.Value, paint, index);
        var whole = region ?? (0, 0, 0, 0);
        var lines = new List<(char Dir, long At, long From, long To, string Role, int Line)>();
        // Every paint in order, as rings (a storey with a polygon block is worked out from these, LayoutPlan.Shape).
        var shaped = s.Ops.Any(o => o is ShapeOp);
        var seq = shaped ? paint.Select(p => (p.Owner, ShapeRing.Rect(Mm.M(p.X1), Mm.M(p.Y1), Mm.M(p.X2), Mm.M(p.Y2)))).ToList() : [];
        foreach (var op in s.Ops)
        {
            switch (op)
            {
                case BlockOp b:
                    if (Rect(b.Range, whole, b.Line) is { } br) { paint.Add((index[b.Space], br.X1, br.Y1, br.X2, br.Y2)); if (shaped) seq.Add((index[b.Space], ShapeRing.Rect(Mm.M(br.X1), Mm.M(br.Y1), Mm.M(br.X2), Mm.M(br.Y2)))); }
                    break;
                case ClearOp c:
                    if (Rect(c.Range, whole, c.Line) is { } cr) { paint.Add((-1, cr.X1, cr.Y1, cr.X2, cr.Y2)); if (shaped) seq.Add((-1, ShapeRing.Rect(Mm.M(cr.X1), Mm.M(cr.Y1), Mm.M(cr.X2), Mm.M(cr.Y2)))); }
                    break;
                case ShapeOp sh:
                    if (ShapeOf(sh, whole) is { } ring) seq.Add((sh.Space == null ? -1 : index[sh.Space], ring));
                    break;
                case EdgeLineOp e:
                    var perp = e.Dir == 'x' ? 'y' : 'x';
                    var (lo, hi) = e.Dir == 'x' ? (whole.Y1, whole.Y2) : (whole.X1, whole.X2);
                    var at = Eval(e.At, e.Dir, e.Dir == 'x' ? whole.X1 : whole.Y1, e.Dir == 'x' ? whole.X2 : whole.Y2, true, e.Line);
                    var from = Eval(e.From, perp, lo, hi, true, e.Line);
                    var to = Eval(e.To, perp, lo, hi, true, e.Line);
                    if (at != null && from != null && to != null)
                    {
                        if (from == to) Err(e.Line, "An edge's span has no length.");
                        else lines.Add((e.Dir, at.Value, Math.Min(from.Value, to.Value), Math.Max(from.Value, to.Value), e.Role, e.Line));
                    }
                    break;
            }
        }
        if (_diags.Count(d => d.Error) > errors) return null;
        if (shaped) return Shaped(s, seq, lines);
        if (paint.Count == 0)
        {
            Warn(s.Line, $"The storey {s.Name} has no spaces.");
        }
        var xs = new SortedSet<long>();
        var ys = new SortedSet<long>();
        foreach (var p in paint) { xs.Add(p.X1); xs.Add(p.X2); ys.Add(p.Y1); ys.Add(p.Y2); }
        foreach (var l in lines)
        {
            if (l.Dir == 'x') { xs.Add(l.At); ys.Add(l.From); ys.Add(l.To); }
            else { ys.Add(l.At); xs.Add(l.From); xs.Add(l.To); }
        }
        var X = xs.ToArray();
        var Y = ys.ToArray();
        var nx = Math.Max(0, X.Length - 1);
        var ny = Math.Max(0, Y.Length - 1);
        var owner = new int[nx, ny];
        for (var i = 0; i < nx; i++) for (var j = 0; j < ny; j++) owner[i, j] = -1;
        foreach (var p in paint)
        {
            var (i0, i1) = (Array.BinarySearch(X, p.X1), Array.BinarySearch(X, p.X2));
            var (j0, j1) = (Array.BinarySearch(Y, p.Y1), Array.BinarySearch(Y, p.Y2));
            for (var i = i0; i < i1; i++) for (var j = j0; j < j1; j++) owner[i, j] = p.Owner;
        }

        // The spaces present, in the programme's order.
        var spaces = new List<SpacePlan>();
        for (var k = 0; k < Layout.Programme.Count; k++)
        {
            var rects = Rects(owner, X, Y, k);
            if (rects.Count == 0) continue;
            var outline = Loops((i, j) => owner[i, j] == k, X, Y);
            var area = rects.Sum(r => (double)(r.X2 - r.X1) * (r.Y2 - r.Y1)) / 1e6;
            var big = rects.MaxBy(r => (double)(r.X2 - r.X1) * (r.Y2 - r.Y1));
            var seed = new Pt((big.X1 + big.X2) / 2, (big.Y1 + big.Y2) / 2);
            var connected = outline.Count(l => !l.Hole) == 1;
            if (!connected) Warn(s.Line, $"„{Layout.Programme[k].Id}” on {s.Name} is in {outline.Count(l => !l.Hole)} separate parts.");
            spaces.Add(new SpacePlan(Layout.Programme[k], k, rects, outline, area, seed, connected));
        }

        var pieces = Pieces(s, X, Y, owner, lines);
        var runs = Runs(s.Name, pieces);
        bool In(int i, int j) => owner[i, j] >= 0 && SpaceKinds.Inside(Layout.Programme[owner[i, j]].Kind);
        var loops = Loops(In, X, Y);
        var tees = new HashSet<Pt>();
        foreach (var p in pieces.Where(p => p.Role != SegmentRoles.None && IsInside(p.Low) && IsInside(p.High)))
            foreach (var e in new[] { End(p, p.From), End(p, p.To) })
                if (loops.Any(l => OnLoop(l, e)) && !loops.Any(l => l.Points.Contains(e))) tees.Add(e);
        var silhouette = new Silhouette(loops, loops.Sum(l => l.Area), [.. tees.OrderBy(t => t.X).ThenBy(t => t.Y)]);
        return new StoreyPlan { Source = s, Xs = X, Ys = Y, Owner = owner, Spaces = spaces, Pieces = pieces, Runs = runs, Silhouette = silhouette };
    }

    static Pt End(Piece p, long along) => p.Vertical ? new Pt(p.C, along) : new Pt(along, p.C);

    static bool OnLoop(Loop l, Pt p)
    {
        for (var i = 0; i < l.Points.Count; i++)
        {
            var (a, b) = (l.Points[i], l.Points[(i + 1) % l.Points.Count]);
            if (a.X == b.X && p.X == a.X && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y)) return true;
            if (a.Y == b.Y && p.Y == a.Y && p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X)) return true;
        }
        return false;
    }

    bool IsInside(int owner) => owner >= 0 && SpaceKinds.Inside(Layout.Programme[owner].Kind);

    void Cut(CutNode n, (long X1, long X2, long Y1, long Y2) part, List<(int, long, long, long, long)> paint, Dictionary<string, int> index)
    {
        if (n is CutLeaf leaf)
        {
            paint.Add((leaf.Space == null ? -1 : index[leaf.Space], part.X1, part.Y1, part.X2, part.Y2));
            return;
        }
        var s = (CutSplit)n;
        var (lo, hi) = s.Dir == 'x' ? (part.X1, part.X2) : (part.Y1, part.Y2);
        var at = new List<long>();
        foreach (var p in s.At)
        {
            if (Eval(p, s.Dir, lo, hi, true, s.Line) is not { } v) return;
            var prev = at.Count > 0 ? at[^1] : lo;
            if (v <= prev || v >= hi)
            {
                Err(s.Line, $"{s.Dir}@{p} ({Mm.Text(v)} m) is not inside the part it cuts ({Mm.Text(prev)} to {Mm.Text(hi)} m{(at.Count > 0 ? ", after the cut before" : "")}).");
                return;
            }
            at.Add(v);
        }
        var bounds = new List<long> { lo };
        bounds.AddRange(at);
        bounds.Add(hi);
        for (var k = 0; k < s.Parts.Count; k++)
        {
            var sub = s.Dir == 'x' ? (bounds[k], bounds[k + 1], part.Y1, part.Y2) : (part.X1, part.X2, bounds[k], bounds[k + 1]);
            Cut(s.Parts[k], sub, paint, index);
        }
    }

    /// <summary>A space's cells as rectangles: each row's runs, stacked while the row above has the same run.</summary>
    static List<(long X1, long Y1, long X2, long Y2)> Rects(int[,] owner, long[] X, long[] Y, int k)
    {
        var o = new List<(long, long, long, long)>();
        var active = new Dictionary<(int, int), int>();
        var nx = owner.GetLength(0);
        var ny = owner.GetLength(1);
        for (var j = 0; j <= ny; j++)
        {
            var runs = new HashSet<(int, int)>();
            if (j < ny)
                for (var i = 0; i < nx; i++)
                {
                    if (owner[i, j] != k) continue;
                    var i0 = i;
                    while (i < nx && owner[i, j] == k) i++;
                    runs.Add((i0, i));
                }
            foreach (var (key, from) in active.ToList())
                if (!runs.Contains(key)) { o.Add((X[key.Item1], Y[from], X[key.Item2], Y[j])); active.Remove(key); }
            foreach (var r in runs) if (!active.ContainsKey(r)) active[r] = j;
        }
        return [.. o.OrderBy(r => r.Item2).ThenBy(r => r.Item1)];
    }

    /// <summary>
    /// The boundary of the cells <paramref name="inside"/> holds, as loops with the region on their left (counter-clockwise outside,
    /// clockwise round holes), straight runs joined; where two parts touch only at a corner they stay two loops.
    /// </summary>
    public static List<Loop> Loops(Func<int, int, bool> inside, long[] X, long[] Y)
    {
        var nx = Math.Max(0, X.Length - 1);
        var ny = Math.Max(0, Y.Length - 1);
        bool In(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && inside(i, j);
        var edges = new Dictionary<Pt, List<(Pt To, bool Used)>>();
        void Add(Pt a, Pt b) => (edges.TryGetValue(a, out var l) ? l : edges[a] = []).Add((b, false));
        for (var i = 0; i <= nx; i++)
            for (var j = 0; j < ny; j++)
            {
                var (w, e) = (In(i - 1, j), In(i, j));
                if (w && !e) Add(new Pt(X[i], Y[j]), new Pt(X[i], Y[j + 1]));
                else if (e && !w) Add(new Pt(X[i], Y[j + 1]), new Pt(X[i], Y[j]));
            }
        for (var j = 0; j <= ny; j++)
            for (var i = 0; i < nx; i++)
            {
                var (s, n) = (In(i, j - 1), In(i, j));
                if (n && !s) Add(new Pt(X[i], Y[j]), new Pt(X[i + 1], Y[j]));
                else if (s && !n) Add(new Pt(X[i + 1], Y[j]), new Pt(X[i], Y[j]));
            }
        static (int, int) Dir(Pt a, Pt b) => (Math.Sign(b.X - a.X), Math.Sign(b.Y - a.Y));
        var loops = new List<Loop>();
        foreach (var start in edges.Keys.OrderBy(p => p.Y).ThenBy(p => p.X).ToList())
        {
            while (edges[start].FindIndex(x => !x.Used) is var k && k >= 0)
            {
                var pts = new List<Pt> { start };
                var cur = start;
                var next = edges[start][k].To;
                edges[start][k] = (next, true);
                while (next != start)
                {
                    var d = Dir(cur, next);
                    var outs = edges[next];
                    // The leftmost turn first: it keeps to the region, so parts meeting at a corner stay apart.
                    var best = -1;
                    var bestRank = int.MaxValue;
                    for (var q = 0; q < outs.Count; q++)
                    {
                        if (outs[q].Used) continue;
                        var nd = Dir(next, outs[q].To);
                        var rank = nd == (-d.Item2, d.Item1) ? 0 : nd == d ? 1 : nd == (d.Item2, -d.Item1) ? 2 : 3;
                        if (rank < bestRank) { bestRank = rank; best = q; }
                    }
                    if (best < 0) break;
                    pts.Add(next);
                    var to = outs[best].To;
                    outs[best] = (to, true);
                    cur = next;
                    next = to;
                }
                loops.Add(new Loop(Simplify(pts)));
            }
        }
        return loops;
    }

    static List<Pt> Simplify(List<Pt> pts)
    {
        var o = new List<Pt>(pts);
        for (var changed = true; changed && o.Count > 3;)
        {
            changed = false;
            for (var i = 0; i < o.Count && o.Count > 3; i++)
            {
                var (a, b, c) = (o[(i + o.Count - 1) % o.Count], o[i], o[(i + 1) % o.Count]);
                if ((a.X == b.X && b.X == c.X) || (a.Y == b.Y && b.Y == c.Y)) { o.RemoveAt(i); changed = true; i--; }
            }
        }
        // Start at the lowest, then leftmost corner: the same loop always written the same way.
        var at = o.Select((p, i) => (p, i)).OrderBy(x => x.p.Y).ThenBy(x => x.p.X).First().i;
        return [.. o.Skip(at), .. o.Take(at)];
    }

    // ─── Pieces, roles and runs ──────────────────────────────────────────

    string DefaultRole(int low, int high, bool vertical, long c)
    {
        var (a, b) = (IsInside(low), IsInside(high));
        if (a && b) return (vertical ? AxesX : AxesY).Any(x => x.At == c) ? SegmentRoles.Structural : SegmentRoles.Partition;
        if (a || b) return SegmentRoles.Shell;
        return SegmentRoles.None;
    }

    List<Piece> Pieces(StoreyLayout s, long[] X, long[] Y, int[,] owner, List<(char Dir, long At, long From, long To, string Role, int Line)> lines)
    {
        var nx = Math.Max(0, X.Length - 1);
        var ny = Math.Max(0, Y.Length - 1);
        int O(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny ? owner[i, j] : -1;
        var units = new List<(bool Vertical, long C, long From, long To, int Low, int High, string Role, bool Override)>();
        for (var i = 0; i <= nx; i++)
            for (var j = 0; j < ny; j++)
                if (O(i - 1, j) is var w && O(i, j) is var e && w != e)
                    units.Add((true, X[i], Y[j], Y[j + 1], w, e, DefaultRole(w, e, true, X[i]), false));
        for (var j = 0; j <= ny; j++)
            for (var i = 0; i < nx; i++)
                if (O(i, j - 1) is var so && O(i, j) is var no && so != no)
                    units.Add((false, Y[j], X[i], X[i + 1], so, no, DefaultRole(so, no, false, Y[j]), false));
        var index = Layout.Programme.Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        foreach (var op in s.Ops)
        {
            var hit = 0;
            if (op is EdgeBetweenOp e)
            {
                var a = e.A == LayoutText.Outside ? -1 : index[e.A];
                var b = e.B == LayoutText.Outside ? -1 : index[e.B];
                for (var k = 0; k < units.Count; k++)
                    if ((units[k].Low == a && units[k].High == b) || (units[k].Low == b && units[k].High == a))
                    { units[k] = units[k] with { Role = e.Role, Override = true }; hit++; }
                if (hit == 0) Warn(e.Line, $"{e.A} and {e.B} do not touch on {s.Name}: the edge is not used.");
            }
            else if (op is EdgeLineOp)
            {
                var l = lines.FirstOrDefault(x => x.Line == op.Line);
                if (l.Line == 0) continue;
                for (var k = 0; k < units.Count; k++)
                    if (units[k].Vertical == (l.Dir == 'x') && units[k].C == l.At && units[k].From >= l.From && units[k].To <= l.To)
                    { units[k] = units[k] with { Role = l.Role, Override = true }; hit++; }
                if (hit == 0) Warn(op.Line, $"No boundary lies on that line on {s.Name}: the edge is not used.");
            }
        }
        // Joined along each line while the owners and the role stay the same.
        var o = new List<Piece>();
        foreach (var g in units.GroupBy(u => (u.Vertical, u.C)).OrderBy(g => g.Key.Vertical ? 0 : 1).ThenBy(g => g.Key.C))
        {
            Piece? cur = null;
            foreach (var u in g.OrderBy(u => u.From))
            {
                if (cur != null && cur.To == u.From && cur.Low == u.Low && cur.High == u.High && cur.Role == u.Role && cur.Override == u.Override) { cur = cur with { To = u.To }; continue; }
                if (cur != null) o.Add(cur);
                cur = new Piece(u.Vertical, u.C, u.From, u.To, u.Low, u.High, u.Role, u.Override);
            }
            if (cur != null) o.Add(cur);
        }
        return o;
    }

    string NameOf(int owner) => owner < 0 ? LayoutText.Outside : Layout.Programme[owner].Id;

    /// <summary>Which side of a shell piece the building is: -1 west or south, +1 east or north, 0 none.</summary>
    int InsideSide(Piece p) => p.Role != SegmentRoles.Shell ? 0 : IsInside(p.Low) ? -1 : IsInside(p.High) ? 1 : 0;

    List<Run> Runs(string storey, List<Piece> pieces)
    {
        var o = new List<(Piece First, List<Piece> All)>();
        foreach (var g in pieces.Where(p => p.Role != SegmentRoles.None).GroupBy(p => (p.Vertical, p.C)))
        {
            List<Piece>? cur = null;
            foreach (var p in g.OrderBy(p => p.From))
            {
                if (cur != null && cur[^1].To == p.From && cur[^1].Role == p.Role && InsideSide(cur[^1]) == InsideSide(p)) { cur.Add(p); continue; }
                if (cur != null) o.Add((cur[0], cur));
                cur = [p];
            }
            if (cur != null) o.Add((cur[0], cur));
        }
        var runs = new List<Run>();
        var used = new Dictionary<string, int>();
        foreach (var (first, all) in o.OrderBy(r => RoleOrder(r.First.Role)).ThenBy(r => r.First.Vertical ? 0 : 1).ThenBy(r => r.First.C).ThenBy(r => r.First.From))
        {
            var (from, to) = (all[0].From, all[^1].To);
            var pairs = all.Select(p => string.Join("/", new[] { NameOf(p.Low), NameOf(p.High) }.OrderBy(x => x, StringComparer.Ordinal))).Distinct().OrderBy(x => x, StringComparer.Ordinal);
            var key = $"{storey}|{first.Role}|{string.Join("+", pairs)}";
            used[key] = used.GetValueOrDefault(key) + 1;
            if (used[key] > 1) key += $"#{used[key]}";
            var side = InsideSide(first);
            Pt a, b;
            if (first.Vertical)
                (a, b) = side > 0 ? (new Pt(first.C, to), new Pt(first.C, from)) : (new Pt(first.C, from), new Pt(first.C, to));
            else
                (a, b) = side < 0 ? (new Pt(to, first.C), new Pt(from, first.C)) : (new Pt(from, first.C), new Pt(to, first.C));
            runs.Add(new Run(first.Vertical, first.C, from, to, first.Role, a, b, all, key));
        }
        return runs;
    }

    /// <summary>The order elements are made in: the shell first, then the structure, partitions, the rest.</summary>
    public static int RoleOrder(string role) => Array.IndexOf(SegmentRoles.All, role) is var i && i >= 0 ? i : 99;

    // ─── Storeys compared ────────────────────────────────────────────────

    StoreyComparison Compare(StoreyPlan below, StoreyPlan above)
    {
        if (below.Shape != null || above.Shape != null) return CompareShaped(below, above);
        var X = below.Xs.Concat(above.Xs).Distinct().OrderBy(x => x).ToArray();
        var Y = below.Ys.Concat(above.Ys).Distinct().OrderBy(y => y).ToArray();
        bool InOf(StoreyPlan s, int i, int j) => IsInside(s.OwnerAt((X[i] + X[i + 1]) / 2.0, (Y[j] + Y[j + 1]) / 2.0));
        var terraces = Loops((i, j) => InOf(below, i, j) && !InOf(above, i, j), X, Y).Where(l => !l.Hole).Select(l =>
        {
            // Outdoor spaces of the storey above drawn over it (a terrace placed on the roof below).
            var outdoor = new SortedSet<string>(StringComparer.Ordinal);
            for (var i = 0; i + 1 < X.Length; i++)
                for (var j = 0; j + 1 < Y.Length; j++)
                {
                    var (cx, cy) = ((X[i] + X[i + 1]) / 2.0, (Y[j] + Y[j + 1]) / 2.0);
                    if (!InOf(below, i, j) || InOf(above, i, j) || !Contains(l, cx, cy)) continue;
                    var o = above.OwnerAt(cx, cy);
                    if (o >= 0 && !SpaceKinds.Inside(Layout.Programme[o].Kind)) outdoor.Add(Layout.Programme[o].Id);
                }
            return (l, (IReadOnlyList<string>)[.. outdoor]);
        }).ToList();
        var cantilevers = Loops((i, j) => InOf(above, i, j) && !InOf(below, i, j), X, Y).Where(l => !l.Hole).ToList();
        return new StoreyComparison(below.Name, terraces, cantilevers);
    }

    /// <summary>Whether a point is inside a loop (even-odd).</summary>
    public static bool Contains(Loop l, double x, double y)
    {
        var inside = false;
        var p = l.Points;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            if ((p[i].Y > y) != (p[j].Y > y) && x < (double)(p[j].X - p[i].X) * (y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
        return inside;
    }

    // ─── Checks ──────────────────────────────────────────────────────────

    void Checks()
    {
        var placed = Storeys.SelectMany(s => s.Spaces).Select(s => s.Space.Id).ToHashSet();
        foreach (var p in Layout.Programme.Where(p => p.Declared && !placed.Contains(p.Id)))
            Warn(p.Line, $"„{p.Id}” is in the programme but on no storey.");
        // The stair is one block through the floors (decision 3586): the same cells on the storeys it is on, one after the other.
        foreach (var stair in Layout.Programme.Where(p => p.Kind == SpaceKinds.Stair))
        {
            StoreyPlan? prev = null;
            foreach (var s in Storeys)
            {
                var here = s.Spaces.FirstOrDefault(x => x.Space.Id == stair.Id);
                var before = prev?.Spaces.FirstOrDefault(x => x.Space.Id == stair.Id);
                if (here != null && before != null && !here.Rects.SequenceEqual(before.Rects))
                    Warn(s.Source.Line, $"The stair „{stair.Id}” is not in the same place on {prev!.Name} and {s.Name}.");
                prev = s;
            }
        }
    }

    /// <summary>A number in metres as the reports write it.</summary>
    public static string M(long mm) => Mm.Text(mm);
    public static string Area(double m2) => m2.ToString("0.00", CultureInfo.InvariantCulture);
}
