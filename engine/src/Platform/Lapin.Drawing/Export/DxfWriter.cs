using System.Globalization;
using System.Reflection;
using System.Text;
using Lapin.Geometry;
using Lapin.Drawing.Views;

namespace Lapin.Drawing.Export;

/// <summary>
/// DXF R2000 (AC1015), the old Lapin's export rewritten: every layer with its
/// colour (ACI and true colour), line type and line weight, entities BYLAYER
/// unless they differ from their layer. A complete minimal R2000 document
/// (tables, blocks, layouts, dictionaries: what strict readers expect) is kept
/// as a skeleton; this writer adds line types to its LTYPE table, layers to
/// its LAYER table and entities to ENTITIES, with handles above the
/// skeleton's, and sets $HANDSEED. Text is windows-1252.
/// </summary>
public sealed class DxfWriter(double patternScale)
{
    // The skeleton's handles: the LTYPE and LAYER tables, model space's block record, the plot-style placeholder.
    const string LtypeTable = "2", LayerTable = "1", ModelSpace = "17", PlotStyle = "13", BlockRecordTable = "9";
    static readonly int[] Weights = [0, 5, 9, 13, 15, 18, 20, 25, 30, 35, 40, 50, 53, 60, 70, 80, 90, 100, 106, 120, 140, 158, 200, 211];
    static readonly (int Index, int R, int G, int B)[] Aci =
        [(1, 255, 0, 0), (2, 255, 255, 0), (3, 0, 255, 0), (4, 0, 255, 255), (5, 0, 0, 255), (6, 255, 0, 255), (7, 0, 0, 0), (8, 128, 128, 128), (9, 192, 192, 192)];

    sealed record LayerDef(string Color, string LineType, int Weight);
    readonly Dictionary<string, LayerDef> _layers = [];
    readonly Dictionary<string, double[]> _lineTypes = [];
    readonly Dictionary<string, string> _lineTypeOf = []; // a pattern (its dashes as text) → its line type's name
    readonly List<string> _out = [];
    // Blocks of the user's (a title block, decision 340): their records and definitions; entities go to the target with its owner.
    readonly List<string> _blockRecords = [];
    readonly List<string> _blocks = [];
    int _blockCount;
    List<string>? _target;
    string _owner = ModelSpace;
    int _handle = 0x100;

    public DxfWriter() : this(1) { }

    string Next() => (_handle++).ToString("X");

    /// <summary>A pen width (mm) as the nearest DXF line weight (1/100 mm).</summary>
    public static int LineWeight(double mm)
    {
        var v = (int)Math.Round(mm * 100);
        return Weights.Aggregate(25, (best, w) => Math.Abs(w - v) < Math.Abs(best - v) ? w : best);
    }

    public static (int R, int G, int B) Rgb(string? css) => HexColor.Bytes(css);

    /// <summary>The nearest ACI colour (black and white both 7, "foreground").</summary>
    public static int AciOf(string? css)
    {
        var (r, g, b) = Rgb(css);
        return Aci.MinBy(a => (r - a.R) * (r - a.R) + (g - a.G) * (g - a.G) + (b - a.B) * (b - a.B)).Index;
    }

    static int TrueColor(string? css) { var (r, g, b) = Rgb(css); return (r << 16) | (g << 8) | b; }
    static string Fmt(double v) => double.IsFinite(v) ? Math.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture) : "0";
    /// <summary>
    /// A symbol table name: what names may not hold (&lt;&gt;/\":;?*|=` and the comma)
    /// as '_', what windows-1252 lacks as \U+XXXX, as AutoCAD writes its own
    /// names in an R2000 DXF; at most 255 characters.
    /// </summary>
    static string Safe(string s) => new string(s.Select(c => "<>/\\\":;?*|=`,".Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim() is { Length: > 0 } t ? Cp1252(t[..Math.Min(255, t.Length)]) : "0";

    /// <summary>A line type for a dash pattern (paper mm), registered once; Continuous for none.</summary>
    string LineType(double[]? dash)
    {
        if (dash is not { Length: > 0 }) return "Continuous";
        var key = string.Join(",", dash.Select(Fmt));
        if (_lineTypeOf.TryGetValue(key, out var hit)) return hit;
        var name = $"LAPIN{_lineTypes.Count + 1}";
        _lineTypes[name] = dash;
        return _lineTypeOf[key] = name;
    }

    /// <summary>Register a layer (its first pen defines it); its DXF name.</summary>
    public string Layer(string raw, string color, double width, double[]? dash)
    {
        var name = Safe(raw);
        if (!_layers.ContainsKey(name)) _layers[name] = new LayerDef(color, LineType(dash), LineWeight(width));
        return name;
    }

    /// <summary>How entities carry colour, weight and line type (decision 1512): <c>hybrid</c> (only where they differ from their layer), <c>bylayer</c> (never), <c>byentity</c> (always).</summary>
    public string Colors { get; init; } = "hybrid";

    IEnumerable<string> Own(string layer, string? color, double? width, double[]? dash)
    {
        if (Colors == "bylayer") yield break;
        var all = Colors == "byentity";
        // A layer the writer did not define (the skeleton's 0, which a block's attribute definitions take): nothing to differ from.
        if (!_layers.TryGetValue(layer, out var l)) yield break;
        if (all)
        {
            if (color != null) { yield return "62"; yield return AciOf(color).ToString(CultureInfo.InvariantCulture); yield return "420"; yield return TrueColor(color).ToString(CultureInfo.InvariantCulture); }
            if (dash != null) { yield return "6"; yield return LineType(dash); }
            if (width is { } ew) { yield return "370"; yield return LineWeight(ew).ToString(CultureInfo.InvariantCulture); }
            if (color != null && HexColor.Alpha(color) is var ea && ea < 0.999) { yield return "440"; yield return (0x02000000 | (int)Math.Round(ea * 255)).ToString(CultureInfo.InvariantCulture); }
            yield break;
        }
        if (color != null && (AciOf(color) != AciOf(l.Color) || TrueColor(color) != TrueColor(l.Color))) { yield return "62"; yield return AciOf(color).ToString(CultureInfo.InvariantCulture); yield return "420"; yield return TrueColor(color).ToString(CultureInfo.InvariantCulture); }
        var lt = LineType(dash);
        if (dash != null && lt != l.LineType) { yield return "6"; yield return lt; }
        if (width is { } w && LineWeight(w) != l.Weight) { yield return "370"; yield return LineWeight(w).ToString(CultureInfo.InvariantCulture); }
        // A colour with an opacity (#rrggbbaa: a material's hatch or fill at an opacity, decision 678) as the entity's transparency: its alpha byte.
        if (color != null && HexColor.Alpha(color) is var alpha && alpha < 0.999) { yield return "440"; yield return (0x02000000 | (int)Math.Round(alpha * 255)).ToString(CultureInfo.InvariantCulture); }
    }

    void Head(string kind, string layer, string? color = null, double? width = null, double[]? dash = null)
    {
        Flush();
        var handle = Next();
        Target.AddRange(["0", kind, "5", handle]);
        // An element's entity in model space in its group (decision 1516): the group as its reactor, its handle in the group.
        if (Group != null && _target == null)
        {
            if (!_groups.TryGetValue(Group, out var g)) _groups[Group] = g = (Next(), []);
            g.Members.Add(handle);
            Target.AddRange(["102", "{ACAD_REACTORS", "330", g.Handle, "102", "}"]);
        }
        Target.AddRange(["330", _owner, "100", "AcDbEntity", "8", layer, .. Own(layer, color, width, dash)]);
        if (XData is { Count: > 0 } x) _pending = (Target, x);
    }

    /// <summary>
    /// The metadata the entities written next carry as XDATA of the application <c>LAPIN</c> (decision 1513): strings such as
    /// <c>class=IfcDoor</c>, <c>guid=…</c>; null or empty: none. Set per pen by <see cref="Page"/>.
    /// </summary>
    public IReadOnlyList<string>? XData { get; set; }
    /// <summary>The element whose GROUP the entities written next join (decision 1516); null: none.</summary>
    public string? Group { get; set; }
    /// <summary>The groups by element, in the order met: each one's handle and its entities' handles; their descriptions by element.</summary>
    readonly Dictionary<string, (string Handle, List<string> Members)> _groups = [];
    public Func<string, string?>? GroupDescription { get; set; }
    (List<string> Into, IReadOnlyList<string> Strings)? _pending;
    bool _wroteXData;

    /// <summary>The last entity's XDATA, at its end (XDATA is an entity's last group): written when the next one starts, or the block or file ends.</summary>
    void Flush()
    {
        if (_pending is not { } p) return;
        _pending = null;
        _wroteXData = true;
        p.Into.AddRange(["1001", AppId, "1002", "{"]);
        // R2000: a string of at most 255 characters.
        foreach (var v in p.Strings) p.Into.AddRange(["1000", Cp1252(v.Replace("\r", " ").Replace("\n", " ")) is var c && c.Length > 255 ? c[..255] : c]);
        p.Into.AddRange(["1002", "}"]);
    }

    /// <summary>The application name Lapin's XDATA is registered under (decision 1513).</summary>
    public const string AppId = "LAPIN";

    List<string> Target => _target ?? _out;

    /// <summary>
    /// A block of the user's: its entities written by <paramref name="body"/> (as model space's would be), its attributes'
    /// definitions after them (tag, default value, where, height, alignment); the block's base point is 0,0.
    /// </summary>
    /// <param name="invisible">Its attributes are invisible (a door block's MARK and TYPE, decision 1515: data, not drawing).</param>
    /// <param name="anonymous">An anonymous block (<c>*D1</c>, a DIMENSION's, decision 1522): its name as given, flag 1.</param>
    public void Block(string rawName, Action body, IReadOnlyList<(string Tag, string Value, Vec2 At, double Height, double Rotation, string Align, string Layer)> attributes, bool invisible = false, bool anonymous = false)
    {
        var name = anonymous ? rawName : Safe(rawName);
        var record = Next();
        _blockCount++;
        _blockRecords.AddRange(["0", "BLOCK_RECORD", "5", record, "330", BlockRecordTable, "100", "AcDbSymbolTableRecord", "100", "AcDbBlockTableRecord", "2", name, "340", "0"]);
        var list = new List<string>();
        list.AddRange(["0", "BLOCK", "5", Next(), "330", record, "100", "AcDbEntity", "8", "0", "100", "AcDbBlockBegin", "2", name,
            "70", anonymous ? "1" : attributes.Count > 0 ? "2" : "0", "10", "0", "20", "0", "30", "0", "3", name, "1", ""]);
        (_target, _owner) = (list, record);
        try
        {
            body();
            Flush();
            foreach (var at in attributes)
            {
                Head("ATTDEF", at.Layer);
                list.AddRange(TextBody(at.At, Cp1252(at.Value), at.Height, at.Rotation, at.Align));
                list.AddRange(["100", "AcDbAttributeDefinition", "3", at.Tag, "2", at.Tag, "70", invisible ? "1" : "0"]);
            }
        }
        finally { Flush(); (_target, _owner) = (null, ModelSpace); }
        list.AddRange(["0", "ENDBLK", "5", Next(), "330", record, "100", "AcDbEntity", "8", "0", "100", "AcDbBlockEnd"]);
        _blocks.AddRange(list);
    }

    /// <summary>A block inserted at 0,0 in model space with its attributes' values (as its definitions place them).</summary>
    /// <param name="where">Where (a door's insertion point, decision 1515); null: 0,0.</param>
    /// <param name="rotation">Its turn (°).</param>
    /// <param name="sx">Its X scale (−1: mirrored, a door of the other hand).</param>
    /// <param name="xdata">Its element's XDATA (decision 1513), on the INSERT itself.</param>
    public void Insert(string rawName, string layer, IReadOnlyList<(string Tag, string Value, Vec2 At, double Height, double Rotation, string Align, string Layer)> attributes,
        Vec2? where = null, double rotation = 0, double sx = 1, bool invisible = false, IReadOnlyList<string>? xdata = null)
    {
        Flush();
        var name = Safe(rawName);
        var insert = Next();
        _out.AddRange(["0", "INSERT", "5", insert, "330", ModelSpace, "100", "AcDbEntity", "8", layer, "100", "AcDbBlockReference"]);
        if (attributes.Count > 0) _out.AddRange(["66", "1"]);
        _out.AddRange(["2", name, "10", Fmt(where?.X ?? 0), "20", Fmt(where?.Y ?? 0), "30", "0"]);
        if (sx != 1) _out.AddRange(["41", Fmt6(sx), "42", "1", "43", "1"]);
        if (Math.Abs(rotation) > 1e-12) _out.AddRange(["50", Fmt6(rotation)]);
        if (xdata is { Count: > 0 })
        {
            _pending = (_out, xdata);
            Flush();
        }
        if (attributes.Count == 0) return;
        foreach (var at in attributes)
        {
            _out.AddRange(["0", "ATTRIB", "5", Next(), "330", insert, "100", "AcDbEntity", "8", at.Layer]);
            _out.AddRange(TextBody(at.At, Cp1252(at.Value), at.Height, at.Rotation, at.Align));
            _out.AddRange(["100", "AcDbAttribute", "2", at.Tag, "70", invisible ? "1" : "0"]);
        }
        _out.AddRange(["0", "SEQEND", "5", Next(), "330", insert, "100", "AcDbEntity", "8", layer]);
    }

    /// <summary>A text's AcDbText part (an attribute's too): where, height, value, rotation, style, alignment.</summary>
    static List<string> TextBody(Vec2 at, string value, double height, double rotation, string align)
    {
        var o = new List<string> { "100", "AcDbText", "10", Fmt(at.X), "20", Fmt(at.Y), "30", "0", "40", Fmt(height), "1", value, "50", Fmt(rotation), "7", "Standard" };
        var h = align == "center" ? 1 : align == "right" ? 2 : 0;
        if (h != 0) o.AddRange(["72", h.ToString(CultureInfo.InvariantCulture), "11", Fmt(at.X), "21", Fmt(at.Y), "31", "0"]);
        return o;
    }

    public void Line(Vec2 a, Vec2 b, string layer, string? color = null, double? width = null, double[]? dash = null)
    {
        Head("LINE", layer, color, width, dash);
        Target.AddRange(["100", "AcDbLine", "10", Fmt(a.X), "20", Fmt(a.Y), "30", "0", "11", Fmt(b.X), "21", Fmt(b.Y), "31", "0"]);
    }

    /// <summary>An LWPOLYLINE; <paramref name="bulges"/>, one a vertex, bend its sides into arcs (group 42, written where not 0; forum topic 344).</summary>
    public void Polyline(IReadOnlyList<Vec2> pts, string layer, bool closed, string? color = null, double? width = null, IReadOnlyList<double>? bulges = null, double[]? dash = null)
    {
        if (pts.Count < 2) return;
        Head("LWPOLYLINE", layer, color, width, dash);
        Target.AddRange(["100", "AcDbPolyline", "90", pts.Count.ToString(CultureInfo.InvariantCulture), "70", closed ? "1" : "0"]);
        for (var i = 0; i < pts.Count; i++)
        {
            Target.AddRange(["10", Fmt(pts[i].X), "20", Fmt(pts[i].Y)]);
            if (bulges != null && i < bulges.Count && Math.Abs(bulges[i]) > 1e-12) Target.AddRange(["42", Fmt6(bulges[i])]);
        }
    }

    public void Circle(Vec2 c, double r, string layer, string? color = null, double? width = null, double[]? dash = null)
    {
        Head("CIRCLE", layer, color, width, dash);
        Target.AddRange(["100", "AcDbCircle", "10", Fmt(c.X), "20", Fmt(c.Y), "30", "0", "40", Fmt(r)]);
    }

    /// <summary>An arc, anticlockwise from <paramref name="startDeg"/> to <paramref name="endDeg"/> (degrees).</summary>
    public void Arc(Vec2 c, double r, double startDeg, double endDeg, string layer, string? color = null, double? width = null, double[]? dash = null)
    {
        Head("ARC", layer, color, width, dash);
        Target.AddRange(["100", "AcDbCircle", "10", Fmt(c.X), "20", Fmt(c.Y), "30", "0", "40", Fmt(r), "100", "AcDbArc", "50", Fmt(startDeg), "51", Fmt(endDeg)]);
    }

    /// <summary>An ellipse: its centre, its major axis (a vector from the centre), minor / major, and its start and end parameters (radians; 0 and 2π: whole).</summary>
    public void Ellipse(Vec2 c, Vec2 major, double ratio, double start, double end, string layer, string? color = null, double? width = null, double[]? dash = null)
    {
        Head("ELLIPSE", layer, color, width, dash);
        Target.AddRange(["100", "AcDbEllipse", "10", Fmt(c.X), "20", Fmt(c.Y), "30", "0", "11", Fmt(major.X), "21", Fmt(major.Y), "31", "0",
            "210", "0", "220", "0", "230", "1", "40", Fmt(ratio), "41", Fmt6(start), "42", Fmt6(end)]);
    }

    static string Fmt6(double v) => double.IsFinite(v) ? Math.Round(v, 9).ToString("0.#########", CultureInfo.InvariantCulture) : "0";

    /// <summary>
    /// A curve's piece (<paramref name="from"/> to <paramref name="to"/> in its parameter, increasing) as DXF has it: a CIRCLE
    /// or an ARC when its axes are equal, else an ELLIPSE, by its principal axes; a mirrored curve (its N clockwise from M)
    /// runs the other way in DXF's anticlockwise parameter.
    /// </summary>
    public void Curve(PenCurve k, double from, double to, string layer, string? color = null, double? width = null, double[]? dash = null)
    {
        if (Principal(k, from, to) is not { } c) return;
        if (c.Circle)
        {
            if (c.Whole) { Circle(c.C, c.Major.Length, layer, color, width, dash); return; }
            var a0 = Math.Atan2(c.Major.Y, c.Major.X);
            Arc(c.C, c.Major.Length, Deg(a0 + c.S0), Deg(a0 + c.S1), layer, color, width, dash);
            return;
        }
        if (c.Whole) { Ellipse(c.C, c.Major, c.Ratio, 0, 2 * Math.PI, layer, color, width, dash); return; }
        Ellipse(c.C, c.Major, c.Ratio, c.S0, c.S1, layer, color, width, dash);
        static double Deg(double rad) { var d = rad * 180 / Math.PI % 360; return d < 0 ? d + 360 : d; }
    }

    /// <summary>
    /// A curve's piece (<paramref name="from"/> to <paramref name="to"/> in its parameter, increasing) by its principal axes, as DXF and
    /// Lapin's drafting hold a circle, an arc or an ellipse: its centre, its major semi-axis (a vector), the minor's ratio to it (the
    /// minor a quarter turn anticlockwise), and the anticlockwise parameters it runs between along them (a mirrored curve, its N
    /// clockwise from M, runs the other way: the ends swap); <c>S0</c> in [0, 2π). Whether it is whole, and a circle (its axes equal).
    /// Null when it has no size.
    /// </summary>
    public static (Vec2 C, Vec2 Major, double Ratio, double S0, double S1, bool Whole, bool Circle)? Principal(PenCurve k, double from, double to)
    {
        // The principal axes: where |M cos t + N sin t| is longest.
        var (m, n) = (k.M, k.N);
        var ts = 0.5 * Math.Atan2(2 * Vec2.Dot(m, n), Vec2.Dot(m, m) - Vec2.Dot(n, n));
        var p = m * Math.Cos(ts) + n * Math.Sin(ts);
        var q = n * Math.Cos(ts) - m * Math.Sin(ts);
        if (q.Length > p.Length) { ts += Math.PI / 2; (p, q) = (q, p * -1); }
        if (p.Length < 1e-12) return null;
        var ccw = Vec2.Cross(p, q) > 0;
        var whole = to - from >= 2 * Math.PI - 1e-9;
        // In P, Q's parameter s = t - ts; anticlockwise: s, or −s when mirrored (the ends swap).
        var (s0, s1) = ccw ? (from - ts, to - ts) : (ts - to, ts - from);
        var ratio = q.Length / p.Length;
        var e0 = Norm(s0);
        return (k.C, p, ratio, e0, e0 + (s1 - s0), whole, Math.Abs(ratio - 1) < 1e-7);
        static double Norm(double a) { a %= 2 * Math.PI; return a < 0 ? a + 2 * Math.PI : a; }
    }

    /// <summary>
    /// The polylines of a pen all of whose chords are among its segments (a sheet's viewport may have cut some: those stay
    /// segments, their arcs found by <see cref="Split"/>), and the segments left. A chord matches a segment end for end, either way.
    /// </summary>
    public static (List<PenPath> Paths, List<(Vec2 A, Vec2 B)> Left) Paths(IReadOnlyList<(Vec2 A, Vec2 B)> segments, IReadOnlyList<PenPath> paths)
    {
        if (paths.Count == 0) return ([], [.. segments]);
        static (long, long, long, long) Key(Vec2 a, Vec2 b)
        {
            var (ka, kb) = ((Math.Round(a.X * 1e6), Math.Round(a.Y * 1e6)), (Math.Round(b.X * 1e6), Math.Round(b.Y * 1e6)));
            if (ka.CompareTo(kb) > 0) (ka, kb) = (kb, ka);
            return ((long)ka.Item1, (long)ka.Item2, (long)kb.Item1, (long)kb.Item2);
        }
        var index = new Dictionary<(long, long, long, long), List<int>>();
        for (var i = 0; i < segments.Count; i++)
        {
            var k = Key(segments[i].A, segments[i].B);
            if (!index.TryGetValue(k, out var l)) index[k] = l = [];
            l.Add(i);
        }
        var used = new bool[segments.Count];
        var found = new List<PenPath>();
        foreach (var path in paths)
        {
            var take = new List<int>();
            var whole = path.Chords.Count >= 2;
            for (var c = 0; whole && c + 1 < path.Chords.Count; c++)
            {
                if ((path.Chords[c + 1] - path.Chords[c]).Length < 1e-12) continue;
                var hit = index.TryGetValue(Key(path.Chords[c], path.Chords[c + 1]), out var l) ? l.FirstOrDefault(i => !used[i] && !take.Contains(i), -1) : -1;
                if (hit < 0) whole = false; else take.Add(hit);
            }
            if (!whole || take.Count == 0) continue;
            foreach (var i in take) used[i] = true;
            found.Add(path);
        }
        return (found, [.. segments.Where((_, i) => !used[i])]);
    }

    /// <summary>
    /// A pen's segments split into those laid along one of its curves and the rest: the curves' runs (a curve, and the
    /// parameter spans its chords still cover, contiguous ones joined) and the segments left as lines. A chord is on a curve
    /// when both its ends are (within a millionth of its size), inside its sweep and less than a fifth of a turn apart.
    /// </summary>
    public static (List<(PenCurve Curve, double From, double To)> Runs, List<(Vec2 A, Vec2 B)> Lines) Split(IReadOnlyList<(Vec2 A, Vec2 B)> segments, IReadOnlyList<PenCurve> curves)
    {
        var runs = new List<(PenCurve, double, double)>();
        if (curves.Count == 0) return (runs, [.. segments]);
        var used = new bool[segments.Count];
        // The segments by their left end, so each curve looks only at those within its reach (a big plan has many of both).
        var order = Enumerable.Range(0, segments.Count).OrderBy(i => Math.Min(segments[i].A.X, segments[i].B.X)).ToArray();
        var left = order.Select(i => Math.Min(segments[i].A.X, segments[i].B.X)).ToArray();
        foreach (var k in curves.Distinct())
        {
            var spans = new List<(double A, double B)>();
            var reach = (k.M.Length + k.N.Length) * 1.000001;
            var first = Array.BinarySearch(left, k.C.X - reach);
            if (first < 0) first = ~first;
            while (first > 0 && left[first - 1] >= k.C.X - reach) first--;
            for (var o = first; o < order.Length && left[o] <= k.C.X + reach; o++)
            {
                var i = order[o];
                if (used[i]) continue;
                var (da, db) = (segments[i].A - k.C, segments[i].B - k.C);
                if (Math.Abs(da.X) > reach || Math.Abs(da.Y) > reach || Math.Abs(db.X) > reach || Math.Abs(db.Y) > reach) continue;
                if (k.ParamOf(segments[i].A) is not { } ta || k.ParamOf(segments[i].B) is not { } tb) continue;
                // An arc's start read a turn later (rounding): it is its start.
                if (!k.Whole) { if (ta > k.T0 + 2 * Math.PI - 1e-7) ta = k.T0; if (tb > k.T0 + 2 * Math.PI - 1e-7) tb = k.T0; }
                var (lo, hi) = ta <= tb ? (ta, tb) : (tb, ta);
                // A chord across the start of a whole curve: its span wraps past 2π.
                if (hi - lo > Math.PI) { if (!k.Whole) continue; (lo, hi) = (hi, lo + 2 * Math.PI); }
                if (hi - lo > 2 * Math.PI / 5 || hi - lo < 1e-12) continue;
                if (!k.Whole && hi > k.T0 + k.Sweep + 1e-7) continue;
                used[i] = true;
                spans.Add((lo, hi));
            }
            if (spans.Count == 0) continue;
            spans.Sort();
            var merged = new List<(double A, double B)>();
            foreach (var s in spans)
                if (merged.Count > 0 && s.A <= merged[^1].B + 1e-7) merged[^1] = (merged[^1].A, Math.Max(merged[^1].B, s.B));
                else merged.Add(s);
            // A whole curve's last run may end where its first begins, a turn later.
            if (k.Whole && merged.Count > 1 && merged[^1].B >= merged[0].A + 2 * Math.PI - 1e-7) { merged[0] = (merged[^1].A, merged[0].B + 2 * Math.PI); merged.RemoveAt(merged.Count - 1); }
            foreach (var (a, b) in merged) runs.Add((k, a, Math.Min(b, a + 2 * Math.PI)));
        }
        return (runs, [.. segments.Where((_, i) => !used[i])]);
    }

    /// <summary>
    /// A HATCH (in-app report #216, decision 1054): its boundary as polyline paths with their bulges, its pattern's lines as laid
    /// (base point, angle, the step to the next line as a vector, dashes), or solid; not associative, no seed points.
    /// </summary>
    public void Hatch(PenHatch h, string layer, string? color = null)
    {
        var loops = h.Boundary.Where(b => b.Pts.Count >= 2).ToList();
        if (loops.Count == 0) return;
        Head("HATCH", layer, color);
        var name = Safe(h.Pattern).Replace(' ', '_').ToUpperInvariant();
        Target.AddRange(["100", "AcDbHatch", "10", "0", "20", "0", "30", "0", "210", "0", "220", "0", "230", "1",
            "2", h.Solid ? "SOLID" : name, "70", h.Solid ? "1" : "0", "71", "0", "91", loops.Count.ToString(CultureInfo.InvariantCulture)]);
        foreach (var b in loops)
        {
            var bent = b.Bulges.Any(x => Math.Abs(x) > 1e-12);
            Target.AddRange(["92", "2", "72", bent ? "1" : "0", "73", "1", "93", b.Pts.Count.ToString(CultureInfo.InvariantCulture)]);
            for (var i = 0; i < b.Pts.Count; i++)
            {
                Target.AddRange(["10", Fmt6(b.Pts[i].X), "20", Fmt6(b.Pts[i].Y)]);
                if (bent) Target.AddRange(["42", Fmt6(i < b.Bulges.Count ? b.Bulges[i] : 0)]);
            }
            Target.AddRange(["97", "0"]);
        }
        // Odd parity (islands are holes); a pattern of the user's (its lines are all here).
        Target.AddRange(["75", "0", "76", h.Solid ? "1" : "2"]);
        if (!h.Solid)
        {
            Target.AddRange(["52", Fmt6(Deg(h.Angle)), "41", Fmt6(h.Scale), "77", "0", "78", h.Lines.Count.ToString(CultureInfo.InvariantCulture)]);
            foreach (var l in h.Lines)
            {
                var k = l.Dir.Length;
                Target.AddRange(["53", Fmt6(Deg(Math.Atan2(l.Dir.Y, l.Dir.X) * 180 / Math.PI)), "43", Fmt6(l.Base.X), "44", Fmt6(l.Base.Y),
                    "45", Fmt6(l.Offset.X), "46", Fmt6(l.Offset.Y), "79", l.Dashes.Count.ToString(CultureInfo.InvariantCulture)]);
                foreach (var d in l.Dashes) Target.AddRange(["49", Fmt6(d)]);
            }
        }
        Target.AddRange(["98", "0"]);
        static double Deg(double d) { d %= 360; return d < 0 ? d + 360 : d; }
    }

    /// <summary>The WIPEOUTVARIABLES object's handle once a wipeout is written (in-app report #310); null: none written.</summary>
    string? _wipeoutVars;

    /// <summary>
    /// A WIPEOUT (in-app report #310), the standard masking entity of AutoCAD and BricsCAD: an image of one pixel stretched over the
    /// loop's box (its insertion point the box's lower left corner, its u and v vectors the box's width and height), clipped to the
    /// loop as a polygon in the image's own coordinates (−0.5…0.5, v pointing down). Its frame is left to the receiving program's
    /// WIPEOUTFRAME, written off: a frame Lapin printed comes as its own polyline, so the file shows what Lapin printed.
    /// </summary>
    public void Wipeout(IReadOnlyList<Vec2> loop, string layer)
    {
        var pts = loop.ToList();
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length < 1e-12) pts.RemoveAt(pts.Count - 1);
        if (pts.Count < 3) return;
        var (x0, y0) = (pts.Min(p => p.X), pts.Min(p => p.Y));
        var (w, h) = (pts.Max(p => p.X) - x0, pts.Max(p => p.Y) - y0);
        if (w < 1e-12 || h < 1e-12) return;
        _wipeoutVars ??= Next();
        Head("WIPEOUT", layer);
        Target.AddRange(["100", "AcDbWipeout", "90", "0", "10", Fmt6(x0), "20", Fmt6(y0), "30", "0", "11", Fmt6(w), "21", "0", "31", "0",
            "12", "0", "22", Fmt6(h), "32", "0", "13", "1", "23", "1", "340", "0", "70", "7", "280", "1", "281", "50", "282", "50", "283", "0",
            "360", "0", "71", "2", "91", (pts.Count + 1).ToString(CultureInfo.InvariantCulture)]);
        foreach (var p in pts.Append(pts[0])) Target.AddRange(["14", Fmt6((p.X - x0) / w - 0.5), "24", Fmt6(0.5 - (p.Y - y0) / h)]);
    }

    static (long, long) PointKey(Vec2 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));

    /// <summary>
    /// The hatches whose strokes are all among <paramref name="segments"/> (end for end, either way) and the segments left
    /// without them: those strokes are written as the hatch (decision 1054).
    /// </summary>
    public static (List<PenHatch> Hatches, List<(Vec2 A, Vec2 B)> Left) Hatched(IReadOnlyList<(Vec2 A, Vec2 B)> segments, IReadOnlyList<PenHatch> hatches)
    {
        var strokes = hatches.Where(h => !h.Solid && h.Strokes.Count > 0).Distinct().ToList();
        if (strokes.Count == 0) return ([], [.. segments]);
        static ((long, long), (long, long)) Key(Vec2 a, Vec2 b)
        {
            var (ka, kb) = (PointKey(a), PointKey(b));
            return ka.CompareTo(kb) <= 0 ? (ka, kb) : (kb, ka);
        }
        var index = new Dictionary<((long, long), (long, long)), List<int>>();
        for (var i = 0; i < segments.Count; i++)
        {
            var k = Key(segments[i].A, segments[i].B);
            if (!index.TryGetValue(k, out var l)) index[k] = l = [];
            l.Add(i);
        }
        var used = new bool[segments.Count];
        var found = new List<PenHatch>();
        foreach (var h in strokes)
        {
            var take = new List<int>();
            var whole = true;
            foreach (var (a, b) in h.Strokes)
            {
                var hit = index.TryGetValue(Key(a, b), out var l) ? l.FirstOrDefault(i => !used[i], -1) : -1;
                if (hit < 0) { whole = false; break; }
                used[hit] = true;
                take.Add(hit);
            }
            if (whole) found.Add(h);
            else foreach (var i in take) used[i] = false;
        }
        return (found, [.. segments.Where((_, i) => !used[i])]);
    }

    /// <summary>The solid hatches whose loops are all among <paramref name="loops"/> (point for point) and the loops left without them.</summary>
    public static (List<PenHatch> Hatches, List<IReadOnlyList<Vec2>> Left) Filled(IReadOnlyList<IReadOnlyList<Vec2>> loops, IReadOnlyList<PenHatch> hatches)
    {
        var solids = hatches.Where(h => h.Solid && h.Loops.Count > 0).Distinct().ToList();
        if (solids.Count == 0) return ([], [.. loops]);
        static string Key(IReadOnlyList<Vec2> l) => string.Join(";", l.Select(p => PointKey(p).ToString()));
        var index = new Dictionary<string, List<int>>();
        for (var i = 0; i < loops.Count; i++)
        {
            var k = Key(loops[i]);
            if (!index.TryGetValue(k, out var l)) index[k] = l = [];
            l.Add(i);
        }
        var used = new bool[loops.Count];
        var found = new List<PenHatch>();
        foreach (var h in solids)
        {
            var take = new List<int>();
            var whole = true;
            foreach (var loop in h.Loops)
            {
                var hit = index.TryGetValue(Key(loop), out var l) ? l.FirstOrDefault(i => !used[i], -1) : -1;
                if (hit < 0) { whole = false; break; }
                used[hit] = true;
                take.Add(hit);
            }
            if (whole) found.Add(h);
            else foreach (var i in take) used[i] = false;
        }
        return (found, [.. loops.Where((_, i) => !used[i])]);
    }

    /// <summary>A filled triangle (SOLID takes its corners 1, 2, 4, 3; a triangle repeats its last).</summary>
    public void Solid(Vec2 a, Vec2 b, Vec2 c, string layer, string? color = null)
    {
        Head("SOLID", layer, color);
        Target.AddRange(["100", "AcDbTrace", "10", Fmt(a.X), "20", Fmt(a.Y), "30", "0", "11", Fmt(b.X), "21", Fmt(b.Y), "31", "0",
            "12", Fmt(c.X), "22", Fmt(c.Y), "32", "0", "13", Fmt(c.X), "23", Fmt(c.Y), "33", "0"]);
    }

    /// <summary>A triangle in space (a body's face, decision 1212): a 3DFACE, its fourth corner its third again.</summary>
    public void Face3d(Vec3 a, Vec3 b, Vec3 c, string layer, string? color = null)
    {
        Head("3DFACE", layer, color);
        Target.AddRange(["100", "AcDbFace", "10", Fmt(a.X), "20", Fmt(a.Y), "30", Fmt(a.Z), "11", Fmt(b.X), "21", Fmt(b.Y), "31", Fmt(b.Z),
            "12", Fmt(c.X), "22", Fmt(c.Y), "32", Fmt(c.Z), "13", Fmt(c.X), "23", Fmt(c.Y), "33", Fmt(c.Z)]);
    }

    /// <summary>
    /// A rotated linear DIMENSION (decision 1522): its block (the dimension as drawn), the point where its line meets the second
    /// extension, its value's middle, the two measured points, its direction (°), the text it shows and what it measures.
    /// </summary>
    public void Dimension(string block, string layer, Vec2 onLine, Vec2 textAt, Vec2 p1, Vec2 p2, double angleDeg, string text, double measure)
    {
        Head("DIMENSION", layer);
        Target.AddRange(["100", "AcDbDimension", "2", block, "10", Fmt(onLine.X), "20", Fmt(onLine.Y), "30", "0", "11", Fmt(textAt.X), "21", Fmt(textAt.Y), "31", "0",
            "70", "32", "71", "5", "42", Fmt6(measure), "1", Cp1252(text.Replace("\r", " ").Replace("\n", " ")), "3", "Standard",
            "100", "AcDbAlignedDimension", "13", Fmt(p1.X), "23", Fmt(p1.Y), "33", "0", "14", Fmt(p2.X), "24", Fmt(p2.Y), "34", "0",
            "50", Fmt6(angleDeg), "100", "AcDbRotatedDimension"]);
    }

    /// <summary>A text: its height in drawing units, its rotation (°), aligned left, centre or right; slanted (°, italic) when asked.</summary>
    public void Text(Vec2 at, string value, double height, string layer, double rotation = 0, string align = "left", string? color = null, double oblique = 0, string? font = null)
    {
        var clean = Cp1252(value.Replace("\r", " ").Replace("\n", " ").Trim());
        if (clean.Length == 0 || !(height > 0)) return;
        Head("TEXT", layer, color);
        Target.AddRange(["100", "AcDbText", "10", Fmt(at.X), "20", Fmt(at.Y), "30", "0", "40", Fmt(height), "1", clean, "50", Fmt(rotation), "7", StyleOf(font)]);
        if (oblique != 0) Target.AddRange(["51", Fmt(oblique)]);
        var h = align == "center" ? 1 : align == "right" ? 2 : 0;
        if (h != 0) Target.AddRange(["72", h.ToString(CultureInfo.InvariantCulture), "11", Fmt(at.X), "21", Fmt(at.Y), "31", "0"]);
        Target.AddRange(["100", "AcDbText"]);
    }

    /// <summary>
    /// A text of several lines as one MTEXT (GitHub issue 95, decision 1310): its lines (each a paragraph, <c>\P</c>, as the
    /// drawing wrapped them), its height and the box's width in drawing units (0: none), its insertion point and where that is on
    /// the text (<paramref name="attach"/>: 1 top left … 9 bottom right), its direction (°), bold or italic. Line spacing is
    /// exact, as the drawing's (<see cref="TextMeasure.LinePitch"/> heights; MTEXT's own is 5/3 of the height at factor 1).
    /// </summary>
    public void MText(Vec2 at, IReadOnlyList<string> lines, double height, double width, int attach, string layer, double rotation = 0, string? color = null, bool bold = false, bool italic = false, string? font = null)
    {
        var style = StyleOf(font);
        if (lines.Count == 0 || !(height > 0)) return;
        static string Escape(string l) => l.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}").Replace("\r", "");
        var body = string.Join("\\P", lines.Select(l => Cp1252(Escape(l))));
        if (bold || italic) body = $"{{\\f{(style == "Standard" ? "Arial" : _styles[style].Family)}|b{(bold ? 1 : 0)}|i{(italic ? 1 : 0)}|c0|p34;{body}}}";
        if (body.Length == 0) return;
        var rad = rotation * Math.PI / 180;
        Head("MTEXT", layer, color);
        Target.AddRange(["100", "AcDbMText", "10", Fmt(at.X), "20", Fmt(at.Y), "30", "0", "40", Fmt(height), "41", Fmt(width > 0 ? width : 0),
            "71", attach.ToString(CultureInfo.InvariantCulture), "72", "1"]);
        // A value longer than 250 characters in pieces of 250 (group 3), the rest last (group 1).
        var k = 0;
        for (; body.Length - k > 250; k += 250) Target.AddRange(["3", body.Substring(k, 250)]);
        Target.AddRange(["1", body[k..], "7", style, "11", Fmt(Math.Cos(rad)), "21", Fmt(Math.Sin(rad)), "31", "0",
            "73", "2", "44", Fmt(TextMeasure.LinePitch * 3 / 5)]);
    }

    /// <summary>
    /// A formatted text as one MTEXT (forum topic 409): its paragraphs (<c>\P</c>), each with its alignment and indents
    /// (<c>\pxi…,l…,q…,t…;</c>, in the text's heights, a list item's marker and tab hanging at its indent), its runs each in braces
    /// with its weight and slant (<c>\f…|b1|i1;</c>), colour (<c>\c…;</c>, blue-green-red as AutoCAD keeps it), height (<c>\H…x;</c>)
    /// and super- or subscript (<c>\S…^;</c>, <c>\S^…;</c>). Lines along the words stay lines, as a whole text's do (decision 1310).
    /// </summary>
    public void MTextRich(Vec2 at, IReadOnlyList<MTextPara> paras, double height, double width, string layer, double rotation = 0, string? color = null, bool bold = false, bool italic = false, string? font = null)
    {
        var style = StyleOf(font);
        if (paras.Count == 0 || !(height > 0)) return;
        var family = style == "Standard" ? "Arial" : _styles[style].Family;
        static string Escape(string l) => l.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}").Replace("\r", "").Replace("\n", " ");
        static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var paragraphs = paras.Any(p => p.List != null || p.Level > 0 || p.Align != "left");
        var b = new StringBuilder();
        for (var k = 0; k < paras.Count; k++)
        {
            var p = paras[k];
            if (k > 0) b.Append("\\P");
            if (paragraphs)
            {
                // Every paragraph says its own: MTEXT carries a paragraph's settings on to the next ones.
                var q = p.Align switch { "center" => "c", "right" => "r", _ => "l" };
                var left = (p.List != null ? p.Level + 1 : p.Level) * 2;
                var first = p.List != null ? -2 : 0;
                b.Append($"\\pxi{N(first)},l{N(left)},q{q},t{N(left)};");
                if (p.List != null && p.Marker != null) b.Append(Cp1252(Escape(p.Marker))).Append("^I");
            }
            foreach (var r in p.Runs)
            {
                if (r.Text.Length == 0) continue;
                b.Append('{');
                if (r.Bold || r.Italic || bold || italic) b.Append($"\\f{family}|b{(r.Bold ? 1 : 0)}|i{(r.Italic ? 1 : 0)}|c0|p34;");
                if (r.Color is { Length: 7 } c && int.TryParse(c[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                    b.Append($"\\c{((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF)};");
                if (Math.Abs(r.Height - 1) > 1e-6) b.Append($"\\H{N(r.Height)}x;");
                var t = Cp1252(Escape(r.Text));
                if (r.Sup || r.Sub)
                {
                    // A stack's own signs are no part of its words.
                    var s = t.Replace(";", ",").Replace("^", " ").Replace("/", " ").Replace("#", " ");
                    b.Append(r.Sup ? $"\\S{s}^;" : $"\\S^{s};");
                }
                else b.Append(t);
                b.Append('}');
            }
        }
        var body = b.ToString();
        if (body.Length == 0) return;
        var rad = rotation * Math.PI / 180;
        Head("MTEXT", layer, color);
        Target.AddRange(["100", "AcDbMText", "10", Fmt(at.X), "20", Fmt(at.Y), "30", "0", "40", Fmt(height), "41", Fmt(width > 0 ? width : 0),
            "71", "1", "72", "1"]);
        var j = 0;
        for (; body.Length - j > 250; j += 250) Target.AddRange(["3", body.Substring(j, 250)]);
        Target.AddRange(["1", body[j..], "7", style, "11", Fmt(Math.Cos(rad)), "21", Fmt(Math.Sin(rad)), "31", "0",
            "73", "2", "44", Fmt(TextMeasure.LinePitch * 3 / 5)]);
    }

    /// <summary>The characters windows-1252 has beyond Latin-1's (its 0x80–0x9F: €, „, …, Š, ž), for <see cref="Cp1252"/>.</summary>
    static readonly HashSet<char> Cp1252Extra = [.. "€‚ƒ„…†‡ˆ‰Š‹ŒŽ‘’“”•–—˜™š›œžŸ"];

    /// <summary>
    /// Text as windows-1252 carries it: what the code page lacks (ă, ș, ț) as \U+XXXX; a character beyond the BMP (an
    /// emoji), which that escape's four digits cannot hold, as one replacement character, not as its two surrogates.
    /// </summary>
    static string Cp1252(string s)
    {
        var b = new StringBuilder(s.Length);
        foreach (var r in s.EnumerateRunes())
        {
            var v = r.Value;
            if (v < 0x80 || (v >= 0xA0 && v <= 0xFF) || (r.IsBmp && Cp1252Extra.Contains((char)v))) b.Append(r.ToString());
            else b.Append($"\\U+{(r.IsBmp ? v : 0xFFFD):X4}");
        }
        return b.ToString();
    }

    List<string> LineTypes()
    {
        var o = new List<string>();
        foreach (var (name, dash) in _lineTypes)
        {
            // Dashes positive, gaps negative, in drawing units.
            var d = dash.Select((v, i) => (i % 2 == 0 ? v : -v) * patternScale).ToArray();
            o.AddRange(["0", "LTYPE", "5", Next(), "330", LtypeTable, "100", "AcDbSymbolTableRecord", "100", "AcDbLinetypeTableRecord",
                "2", name, "70", "0", "3", name, "72", "65", "73", d.Length.ToString(CultureInfo.InvariantCulture), "40", Fmt(d.Sum(Math.Abs))]);
            foreach (var v in d) o.AddRange(["49", Fmt(v), "74", "0"]);
        }
        return o;
    }

    List<string> LayerTableRecords()
    {
        var o = new List<string>();
        foreach (var (name, l) in _layers)
        {
            if (SkeletonLayers.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            o.AddRange(["0", "LAYER", "5", Next(), "330", LayerTable, "100", "AcDbSymbolTableRecord", "100", "AcDbLayerTableRecord",
                "2", name, "70", "0", "62", AciOf(l.Color).ToString(CultureInfo.InvariantCulture), "420", TrueColor(l.Color).ToString(CultureInfo.InvariantCulture),
                "6", l.LineType, "370", l.Weight.ToString(CultureInfo.InvariantCulture), "390", PlotStyle]);
        }
        return o;
    }

    static string Skeleton()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Lapin.Drawing.Export.dxf-r2000-skeleton.dxf")!;
        // LF whatever the checkout did to the file (Git on Windows may turn it to CRLF): the placeholders end in \n.
        return new StreamReader(s).ReadToEnd().ReplaceLineEndings("\n");
    }

    /// <summary>The text styles of installed fonts the texts named (decision 1601), by style name: the family and its file.</summary>
    readonly Dictionary<string, (string Family, string File)> _styles = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The text style a text in this font is written with: Standard (txt) for Lapin's own fonts, as always; an installed font's
    /// family names a STYLE of its own (decision 1601) whose font file is the face's file name (the family's with ".ttf" when
    /// the font is not on this computer), with AutoCAD's ACAD XDATA naming the family, so a CAD program finds the same font.
    /// </summary>
    string StyleOf(string? font)
    {
        if (Fonts.InstalledFonts.IsBuiltin(font)) return "Standard";
        var name = Safe(font!.Trim());
        if (name.Length == 0 || name.Equals("Standard", StringComparison.OrdinalIgnoreCase)) return "Standard";
        if (!_styles.ContainsKey(name))
            _styles[name] = (font.Trim(), Fonts.InstalledFonts.Resolve(font, false, false) is { } f ? Path.GetFileName(f.Face.Path) : font.Trim() + ".ttf");
        return name;
    }

    List<string> StyleRecords()
    {
        var o = new List<string>();
        foreach (var (name, (family, file)) in _styles)
            o.AddRange(["0", "STYLE", "5", Next(), "330", "5", "100", "AcDbSymbolTableRecord", "100", "AcDbTextStyleTableRecord",
                "2", name, "70", "0", "40", "0.0", "41", "1.0", "50", "0.0", "71", "0", "42", "2.5", "3", Cp1252(file), "4", "",
                "1001", "ACAD", "1000", Cp1252(family), "1071", "34"]);
        return o;
    }

    /// <summary>The layers the skeleton has already.</summary>
    static readonly string[] SkeletonLayers = ["0", "Defpoints"];
    const int SkeletonLineTypes = 3;

    /// <summary>The document, windows-1252 encoded.</summary>
    /// <summary>The drawing's units as $INSUNITS says them: 4 millimetres (Lapin's own), 6 metres (map coordinates, decision 447).</summary>
    public int Units { get; init; } = 4;

    public byte[] Bytes(string comment)
    {
        Flush();
        var lt = LineTypes();
        var layers = LayerTableRecords();
        var styles = StyleRecords();
        var layerCount = SkeletonLayers.Length + _layers.Keys.Count(n => !SkeletonLayers.Contains(n, StringComparer.OrdinalIgnoreCase));
        static string Pairs(List<string> l) => string.Concat(l.Select((v, i) => (i % 2 == 0 ? v.PadLeft(3) : v) + "\n"));
        var text = Skeleton();
        var nl = text.IndexOf('\n', 4);
        text = "999\n" + comment.Replace("\n", " ") + text[nl..];
        if (Units != 4) text = text.Replace("$INSUNITS\n 70\n4\n", $"$INSUNITS\n 70\n{Units.ToString(CultureInfo.InvariantCulture)}\n");
        text = text.Replace("{{BLOCKRECORDS}}\n", Pairs(_blockRecords)).Replace("{{BLOCKS}}\n", Pairs(_blocks))
            .Replace("{{BLOCKRECORDCOUNT}}", (2 + _blockCount).ToString(CultureInfo.InvariantCulture));
        // The installed fonts' text styles after Standard (decision 1601).
        if (styles.Count > 0)
        {
            const string styleHead = "STYLE\n  5\n5\n330\n0\n100\nAcDbSymbolTable\n 70\n1\n", styleTail = "  3\ntxt\n  4\n\n  0\nENDTAB\n";
            text = text.Replace(styleHead, styleHead[..^2] + (1 + _styles.Count).ToString(CultureInfo.InvariantCulture) + "\n")
                .Replace(styleTail, "  3\ntxt\n  4\n\n" + Pairs(styles) + "  0\nENDTAB\n");
        }
        text = text.Replace("{{LTYPES}}\n", Pairs(lt)).Replace("{{LAYERS}}\n", Pairs(layers)).Replace("{{ENTITIES}}\n", Pairs(_out)).Replace("{{HANDSEED}}", _handle.ToString("X"))
            .Replace("{{LTYPECOUNT}}", (SkeletonLineTypes + _lineTypes.Count).ToString(CultureInfo.InvariantCulture)).Replace("{{LAYERCOUNT}}", layerCount.ToString(CultureInfo.InvariantCulture));
        // Lapin's application registered when an entity carries its XDATA (decision 1513): one more APPID record after the skeleton's.
        if (_wroteXData)
        {
            const string head = "APPID\n  5\n3\n330\n0\n100\nAcDbSymbolTable\n 70\n3\n", tail = "EZDXF\n 70\n0\n  0\nENDTAB\n";
            text = text.Replace(head, head[..^2] + "4\n").Replace(tail, "EZDXF\n 70\n0\n" + Pairs(["0", "APPID", "5", Next(), "330", "3", "100", "AcDbSymbolTableRecord", "100", "AcDbRegAppTableRecord", "2", AppId, "70", "0"]) + "  0\nENDTAB\n");
            text = System.Text.RegularExpressions.Regex.Replace(text, "(\\$HANDSEED\n  5\n)[0-9A-F]+", m => m.Groups[1].Value + _handle.ToString("X"));
        }
        // Wipeouts (in-app report #310): their classes, and the drawing's WIPEOUTFRAME as the ACAD_WIPEOUT_VARS object (off, see Wipeout).
        if (_wipeoutVars != null)
        {
            const string tool = "WipeOut|AutoCAD Express Tool|expresstools@autodesk.com";
            var classes = text.IndexOf("  2\nCLASSES\n", StringComparison.Ordinal);
            var classesEnd = classes < 0 ? -1 : text.IndexOf("  0\nENDSEC\n", classes, StringComparison.Ordinal);
            if (classesEnd >= 0)
                text = text[..classesEnd] + Pairs(["0", "CLASS", "1", "WIPEOUT", "2", "AcDbWipeout", "3", tool, "90", "127", "280", "0", "281", "1",
                    "0", "CLASS", "1", "WIPEOUTVARIABLES", "2", "AcDbWipeoutVariables", "3", tool, "90", "0", "280", "0", "281", "0"]) + text[classesEnd..];
            const string root = "  0\nDICTIONARY\n  5\nA\n330\n0\n100\nAcDbDictionary\n281\n1\n";
            text = text.Replace(root, root + Pairs(["3", "ACAD_WIPEOUT_VARS", "350", _wipeoutVars]));
            var end = text.LastIndexOf("  0\nENDSEC\n", StringComparison.Ordinal);
            text = text[..end] + Pairs(["0", "WIPEOUTVARIABLES", "5", _wipeoutVars, "102", "{ACAD_REACTORS", "330", "A", "102", "}", "330", "A",
                "100", "AcDbWipeoutVariables", "70", "0"]) + text[end..];
        }
        // The elements' groups (decision 1516): unnamed (*A1, *A2…) in the ACAD_GROUP dictionary, each GROUP before the OBJECTS' end.
        if (_groups.Count > 0)
        {
            const string dict = "  0\nDICTIONARY\n  5\nC\n330\nA\n100\nAcDbDictionary\n281\n1\n";
            var entries = new List<string>();
            var objects = new List<string>();
            var n = 0;
            foreach (var (element, g) in _groups)
            {
                entries.AddRange(["3", $"*A{++n}", "350", g.Handle]);
                objects.AddRange(["0", "GROUP", "5", g.Handle, "102", "{ACAD_REACTORS", "330", "C", "102", "}", "330", "C", "100", "AcDbGroup",
                    "300", Cp1252(GroupDescription?.Invoke(element) ?? element), "70", "1", "71", "1"]);
                foreach (var h in g.Members) objects.AddRange(["340", h]);
            }
            text = text.Replace(dict, dict + Pairs(entries));
            var end = text.LastIndexOf("  0\nENDSEC\n", StringComparison.Ordinal);
            text = text[..end] + Pairs(objects) + text[end..];
        }
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1252).GetBytes(text);
    }

    /// <summary>
    /// Pages of pens (paper mm, y down) as one DXF each, y up, at 1:1 in mm. Pens of a block (a title block, decision 340) are
    /// written as that block's definition, inserted at 0,0, their live texts (a tag) as its attributes.
    /// </summary>
    /// <param name="warnings">Where what could not be written as drawn is reported (a fill that would not triangulate, written as its outline).</param>
    /// <param name="options">A profile's layer map, colour mode, content and metadata (forum topic 361, decisions 1510–1513); null: Lapin's classic DXF.</param>
    public static byte[] Page(PaperPage page, string comment, int units = 4, List<string>? warnings = null, DxfExportOptions? options = null)
    {
        var w = new DxfWriter { Units = units, Colors = options?.Colors ?? "hybrid", GroupDescription = options?.GroupDescription };
        var map = options?.Map;
        Func<Vec2, Vec2> onPage = p => new(p.X, page.H - p.Y);
        // A point as the file has it: on the page (y up), or as it is inside a block's definition (its own frame, decision 1515).
        var P = onPage;
        // A pen's layer as the map names it (its classic name, its element's class and category; a text's, the pen it came with); a row's colour and weight define the layer.
        string L(string raw, Pen pen, string color, double width, double[]? dash, string? textOf = null)
        {
            if (map == null || map.Classic) return w.Layer(raw, color, width, dash);
            var mat = pen.Source?.Material is { } mid ? options?.MaterialOf?.Invoke(mid) : null;
            var spec = DxfLayers.Resolve(map, new DxfLayerKey(raw, pen.Source?.Class, pen.Source?.Category, textOf)
                { Material = mat?.Name, MaterialCategory = mat?.Category, Component = pen.Source?.Component });
            var c = spec.Color is { } sc ? int.TryParse(sc, NumberStyles.Integer, CultureInfo.InvariantCulture, out var aci) && aci is > 0 and < 256 ? Lapin.Drawing.Import.DxfColors.Aci(aci) : sc : color;
            return w.Layer(spec.Name, c, spec.Weight ?? width, dash);
        }
        var modelOnly = options?.Content == "model";
        // The formatted texts whose MTEXT is written (forum topic 409): their pieces in the other colours' pens are left to it.
        var richHeads = page.Pens.SelectMany(p => p.Texts).Select(t => t.Paragraph).Where(m => m?.Rich != null).OfType<MText>().ToHashSet();
        void Draw(Pen pen, Func<PenText, bool> keep)
        {
            // The model's lines alone (a fabrication profile): no annotations, drafting, texts, hatches or fills.
            if (modelOnly && (pen.Source == null || pen.Layer is PenLayer.Hatch or PenLayer.Fill)) return;
            w.XData = pen.Source?.Element is { } element ? options?.XData?.Invoke(element) : null;
            w.Group = options?.Groups == true ? pen.Source?.Element : null;
            try { DrawPen(pen, keep); }
            finally { w.XData = null; w.Group = null; }
        }
        void DrawPen(Pen pen, Func<PenText, bool> keep)
        {
            if (pen.Fill != null && pen.Loops.Count > 0)
            {
                var layer = L(pen.Layer, pen, pen.Fill, 0, null);
                var failed = new List<Vec2[]>();
                // A filled shape's or a solid hatch's loops, all there: one solid HATCH on its boundary (decision 1054); the rest as triangles.
                var (solids, loops) = Filled(pen.Loops, pen.Hatches);
                // A wipeout's fill as a WIPEOUT, loop by loop (in-app report #310).
                foreach (var h in solids)
                    if (h.Map(P) is not { } mapped) loops.AddRange(h.Loops);
                    else if (h.IsWipeout) foreach (var l in mapped.Loops) w.Wipeout(l, layer);
                    else w.Hatch(mapped, layer, pen.Fill);
                foreach (var (a, b, c) in Triangles(loops, failed)) w.Solid(P(a), P(b), P(c), layer, pen.Fill);
                // A fill that would not triangulate: its outline and holes, in its colour, rather than nothing.
                foreach (var loop in failed) w.Polyline(loop.Select(P).ToList(), layer, true, pen.Fill);
                if (failed.Count > 0) warnings?.Add($"A fill on layer {pen.Layer} could not be filled in the DXF: its outline ({failed.Count} loop{(failed.Count == 1 ? "" : "s")}) is written instead.");
            }
            if (pen.Stroke != null && pen.Segments.Count > 0)
            {
                var layer = L(pen.Layer, pen, pen.Stroke, pen.Width, pen.Dash);
                // A drafted polyline whose chords are all still there as one LWPOLYLINE with its bulges (forum topic 344, decision 998);
                // the chords along an exact curve as that curve (a CIRCLE, an ARC, an ELLIPSE); the rest as lines.
                // A hatch's strokes, all there, as one HATCH (decision 1054).
                var (hatches, unhatched) = Hatched(pen.Segments, pen.Hatches);
                foreach (var h in hatches)
                    if (h.Map(P) is { } mapped) w.Hatch(mapped, layer, pen.Stroke);
                    else unhatched.AddRange(h.Strokes);
                var (paths, rest) = Paths(unhatched, pen.Paths);
                foreach (var path in paths) w.Polyline([.. path.Pts.Select(P)], layer, path.Closed, pen.Stroke, pen.Width, [.. path.Bulges.Select(b => -b)], pen.Dash);
                var (runs, lines) = Split(rest, pen.Curves);
                foreach (var (k, from, to) in runs) w.Curve(k.Map(P), from, to, layer, pen.Stroke, pen.Width, pen.Dash);
                foreach (var (a, b) in lines) w.Line(P(a), P(b), layer, pen.Stroke, pen.Width, pen.Dash);
            }
            if (pen.Texts.Count > 0 && !modelOnly)
            {
                var layer = L("TEXT", pen, pen.Stroke ?? "#000000", 0.18, null, pen.Layer);
                // A drafted text's lines as one MTEXT (decision 1310), when its first line is here; a line whose first is not (cut off by a
                // viewport's frame) is written on its own.
                var heads = pen.Texts.Where(keep).Select(t => t.Paragraph).OfType<MText>().ToHashSet();
                foreach (var t in pen.Texts.Where(keep))
                {
                    // A formatted text's pieces, in whatever colour's pen they are: its MTEXT holds them (forum topic 409).
                    if (t.PartOf is { } part && (heads.Contains(part) || (part.Rich != null && richHeads.Contains(part)))) continue;
                    if (t.Paragraph is { Rich: { } rich } rp)
                    {
                        var r0 = t.Angle * Math.PI / 180;
                        var (top0, _) = Placed(t);
                        top0 += new Vec2(-Math.Sin(r0), Math.Cos(r0)) * t.Height;
                        var bh = rp.BaseHeight > 0 ? rp.BaseHeight : t.Height;
                        w.MTextRich(top0, rich, bh, rp.WidthInHeights * t.Height * 1.1, t.Layer is { Length: > 0 } rl ? L(rl, pen, pen.Stroke ?? "#000000", 0.18, null, pen.Layer) : layer,
                            t.Angle, pen.Stroke, rp.Bold, rp.Italic, t.Font);
                        continue;
                    }
                    if (t.Paragraph is { } para)
                    {
                        // The MTEXT hangs from the top of its first line: the line's point raised by its height, the column its anchor's.
                        // Its box a tenth wider than the drawing's, so a CAD font a little wider than Helvetica does not wrap it again.
                        var r = t.Angle * Math.PI / 180;
                        var (top, align0) = Placed(t);
                        top += new Vec2(-Math.Sin(r), Math.Cos(r)) * t.Height;
                        var column = align0 switch { "center" => 2, "right" => 3, _ => 1 };
                        w.MText(top, para.Lines, t.Height, para.WidthInHeights * t.Height * 1.1, column, t.Layer is { Length: > 0 } pl ? L(pl, pen, pen.Stroke ?? "#000000", 0.18, null, pen.Layer) : layer,
                            t.Angle, pen.Stroke, para.Bold, para.Italic, t.Font);
                        continue;
                    }
                    var (at, align) = Placed(t);
                    // A text with a layer of its own (a room stamp's line, report #215) goes there; the others to TEXT, as always.
                    var own = t.Layer is { Length: > 0 } tl ? L(tl, pen, pen.Stroke ?? "#000000", 0.18, null, pen.Layer) : layer;
                    w.Text(at, t.Text, t.Height, own, t.Angle, align, pen.Stroke, t.Italic ? 12 : 0, t.Font);
                }
            }
        }
        // DXF texts sit on their baseline; a middle one comes down half its height.
        (Vec2 At, string Align) Placed(PenText t)
        {
            var rad = t.Angle * Math.PI / 180;
            var at = P(t.At) - (t.Baseline == "middle" ? new Vec2(-Math.Sin(rad), Math.Cos(rad)) * (t.Height / 2) : new Vec2(0, 0));
            return (at, t.Anchor switch { "middle" => "center", "end" => "right", _ => "left" });
        }
        var inserts = new List<(string Name, List<(string, string, Vec2, double, double, string, string)> Attributes)>();
        foreach (var group in page.Pens.Where(p => p.Block != null && !modelOnly).GroupBy(p => p.Block!))
        {
            var attributes = new List<(string Tag, string Value, Vec2 At, double Height, double Rotation, string Align, string Layer)>();
            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pen in group)
                foreach (var t in pen.Texts.Where(t => t.Tag != null))
                {
                    // A tag has no spaces (a DXF attribute's tag may not); a second of one name numbered from the cleaned one.
                    var clean = Safe(t.Tag!).ToUpperInvariant().Replace(' ', '_');
                    var tag = clean;
                    for (var n = 2; !tags.Add(tag); n++) tag = $"{clean}_{n}";
                    var (at, align) = Placed(t);
                    attributes.Add((tag, t.Text.Replace("\r", " ").Replace("\n", " ").Trim(), at, t.Height, t.Angle, align, L("TEXT", pen, pen.Stroke ?? "#000000", 0.18, null, pen.Layer)));
                }
            w.Block(group.Key, () => { foreach (var pen in group) Draw(pen, t => t.Tag == null); }, attributes);
            inserts.Add((group.Key, attributes));
        }
        // Elements of the profile's block categories (doors, windows, furniture: decision 1515) as BLOCKs and INSERTs: each one's pens
        // in its own frame, one BLOCK per distinct drawing (hashed at 0.01 units), an INSERT for each with its turn and hand.
        var blocked = Blocks(page.Pens, options, modelOnly, out var blockInserts);
        void Define(string name, List<Pen> local)
        {
            P = p => p;
            try
            {
                var defs = new List<(string, string, Vec2, double, double, string, string)> { ("MARK", "", new Vec2(0, 0), 1, 0, "left", "0"), ("TYPE", "", new Vec2(0, 0), 1, 0, "left", "0") };
                w.Block(name, () => { foreach (var lp in local) DrawPen(lp, _ => false); }, defs, invisible: true);
            }
            finally { P = onPage; }
        }
        foreach (var (name, local) in blockInserts.Where(b => b.Local != null).Select(b => (b.Name, b.Local!))) Define(name, local);
        // Linear dimensions as DIMENSION entities (decision 1522): each segment whose strokes are all on the page, its strokes and
        // texts drawn into its anonymous block and left out of the pens.
        var dims = options?.NativeDimensions == true && !modelOnly ? Dims(page.Pens) : null;
        foreach (var pen in page.Pens.Where(p => p.Block == null).Select(p => dims?.Without(p) ?? p))
        {
            if (!blocked.Contains(pen)) { Draw(pen, _ => true); continue; }
            // A blocked element's texts stay loose (a number differs per instance).
            if (pen.Texts.Count == 0) continue;
            var texts = new Pen(pen.Layer, pen.Stroke, pen.Width, null, null) { Source = pen.Source };
            texts.Texts.AddRange(pen.Texts);
            Draw(texts, _ => true);
        }
        var dimCount = 0;
        foreach (var d in dims?.Found ?? [])
        {
            var name = $"*D{++dimCount}";
            var layer = L("DIMENSION", d.Strokes.FirstOrDefault().Pen ?? d.Texts.FirstOrDefault().Pen ?? new Pen("DIMENSION", "#000000", 0.13, null, null), "#000000", 0.13, null);
            w.Block(name, () =>
            {
                foreach (var (pen, (a, b)) in d.Strokes) w.Line(P(a), P(b), L(pen.Layer, pen, pen.Stroke ?? "#000000", pen.Width, pen.Dash), pen.Stroke, pen.Width, pen.Dash);
                foreach (var (pen, t) in d.Texts)
                {
                    var (at, align) = Placed(t);
                    w.Text(at, t.Text, t.Height, L("TEXT", pen, pen.Stroke ?? "#000000", 0.18, null, "DIMENSION"), t.Angle, align, pen.Stroke, t.Italic ? 12 : 0);
                }
            }, [], anonymous: true);
            var p1 = P(d.D.P1);
            var dir = P(d.D.P1 + d.D.Dir) - p1;
            var ang = Math.Atan2(dir.Y, dir.X) * 180 / Math.PI;
            if (ang < 0) ang += 360;
            var mapped = d.D with { P1 = p1, P2 = P(d.D.P2), Dir = dir };
            w.Dimension(name, layer, P(d.D.OnLine), P(d.D.TextAt), p1, mapped.P2, ang, d.D.Raised ? RaisedDigits.ForMText(d.D.Text) : d.D.Text, mapped.Measure);
        }
        foreach (var b in blockInserts)
        {
            var src = b.Source;
            var o = P(b.Frame.Origin);
            var (xd, yd) = (P(b.Frame.Origin + b.Frame.X.Normalized()) - o, P(b.Frame.Origin + b.Frame.Y.Normalized()) - o);
            var mirrored = Vec2.Cross(xd, yd) < 0;
            var dir = mirrored ? xd * -1 : xd;
            var rot = Math.Atan2(dir.Y, dir.X) * 180 / Math.PI;
            if (rot < 0) rot += 360;
            var values = options?.BlockAttributes?.Invoke(src.Element!) ?? [];
            var layer = L(PenLayer.Seen, new Pen(PenLayer.Seen, null, 0, null, null) { Source = src }, "#000000", 0.25, null);
            var attribs = new List<(string, string, Vec2, double, double, string, string)>();
            foreach (var tag in new[] { "MARK", "TYPE" })
                attribs.Add((tag, values.FirstOrDefault(v => v.Tag == tag).Value ?? "", o, 1, 0, "left", layer));
            w.Insert(b.Name, layer, attribs, o, rot, mirrored ? -1 : 1, invisible: true, xdata: options?.XData?.Invoke(src.Element!));
        }
        var title = new Pen("TITLE", "#000000", 0.25, null, null);
        foreach (var (name, attributes) in inserts) w.Insert(name, L("TITLE", title, "#000000", 0.25, null), attributes);
        return w.Bytes(comment);
    }

    /// <summary>One element written as a block (decision 1515): the block's name, its element's source and frame, and the pens in that frame when this one defines the block (null: a block defined before).</summary>
    sealed record BlockUse(string Name, PenSource Source, PenFrame Frame, List<Pen>? Local);

    /// <summary>
    /// The pens drawn as blocks, and the blocks: an element of a block category with a frame (on a sheet, once per viewport), its pens
    /// taken into its frame (unit axes, so in the drawing's units); a drawing hashed at 0.01 units (layers, pens, every segment,
    /// curve, loop and hatch, in any order) that matches an earlier one reuses its block, else defines a new one named after the
    /// element (<see cref="DxfExportOptions.BlockName"/>), <c>_2</c>, <c>_3</c> for the next variants of a name.
    /// </summary>
    static HashSet<Pen> Blocks(IReadOnlyList<Pen> pens, DxfExportOptions? options, bool modelOnly, out List<BlockUse> uses)
    {
        uses = [];
        var blocked = new HashSet<Pen>();
        if (options is not { Blocks.Count: > 0 }) return blocked;
        var byHash = new Dictionary<string, string>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = pens.Where(p => p.Block == null && p.Source is { Element: not null, Frame: not null } s && s.Category is { } c && options.Blocks.Contains(c))
            .GroupBy(p => (p.Source!.Element!, p.Viewport));
        foreach (var g in groups)
        {
            var src = g.First().Source!;
            var frame = src.Frame!;
            var local = g.Where(p => !modelOnly || p.Layer is not (PenLayer.Hatch or PenLayer.Fill)).Select(p => Local(p, frame)).Where(p => p.Segments.Count > 0 || p.Loops.Count > 0).ToList();
            if (local.Count == 0) continue;
            var hash = Hash(local);
            List<Pen>? defines = null;
            if (!byHash.TryGetValue(hash, out var name))
            {
                var stem = Safe(options.BlockName?.Invoke(src.Element!) ?? src.Class).Replace(' ', '_');
                name = stem;
                for (var n = 2; !names.Add(name); n++) name = $"{stem}_{n}";
                byHash[hash] = name;
                defines = local;
            }
            uses.Add(new BlockUse(name, src, frame, defines));
            foreach (var p in g) blocked.Add(p);
        }
        return blocked;
    }

    /// <summary>The dimensions found whole on a page and what they take out of its pens (decision 1522).</summary>
    sealed class DimsFound
    {
        public readonly List<(PenDimension D, List<(Pen Pen, (Vec2 A, Vec2 B) Seg)> Strokes, List<(Pen Pen, PenText Text)> Texts)> Found = [];
        public readonly Dictionary<Pen, HashSet<int>> Segments = new(ReferenceEqualityComparer.Instance);
        public readonly HashSet<PenText> TextsTaken = new(ReferenceEqualityComparer.Instance);

        /// <summary>The pen without what went into the dimensions' blocks (the pen itself when nothing did).</summary>
        public Pen Without(Pen p)
        {
            var segs = Segments.GetValueOrDefault(p);
            var takesText = p.Texts.Any(TextsTaken.Contains);
            if (segs == null && !takesText) return p;
            var o = new Pen(p.Layer, p.Stroke, p.Width, p.Fill, p.Dash) { Viewport = p.Viewport, Block = p.Block, Clip = p.Clip, Source = p.Source };
            o.Segments.AddRange(p.Segments.Where((_, i) => segs == null || !segs.Contains(i)));
            o.Loops.AddRange(p.Loops); o.Curves.AddRange(p.Curves); o.Paths.AddRange(p.Paths); o.Hatches.AddRange(p.Hatches); o.Images.AddRange(p.Images);
            o.Texts.AddRange(p.Texts.Where(t => !TextsTaken.Contains(t)));
            return o;
        }
    }

    /// <summary>
    /// The page's linear dimensions whose strokes are all among its pens' segments (end for end, either way, in the same viewport),
    /// each once, with its texts (those naming it); a dimension a viewport or a crop cut stays loose.
    /// </summary>
    static DimsFound Dims(IReadOnlyList<Pen> pens)
    {
        var o = new DimsFound();
        static ((long, long), (long, long)) Key(Vec2 a, Vec2 b) { var (ka, kb) = (PointKey(a), PointKey(b)); return ka.CompareTo(kb) <= 0 ? (ka, kb) : (kb, ka); }
        var index = new Dictionary<(string?, ((long, long), (long, long))), List<(Pen, int)>>();
        var texts = new Dictionary<(string?, string), List<(Pen, PenText)>>();
        foreach (var p in pens.Where(p => p.Block == null))
        {
            for (var i = 0; i < p.Segments.Count; i++)
                {
                    var k = (p.Viewport, Key(p.Segments[i].A, p.Segments[i].B));
                    if (!index.TryGetValue(k, out var l)) index[k] = l = [];
                    l.Add((p, i));
                }
            foreach (var t in p.Texts.Where(t => t.Dimension != null))
            {
                var k = (p.Viewport, t.Dimension!);
                if (!texts.TryGetValue(k, out var l)) texts[k] = l = [];
                l.Add((p, t));
            }
        }
        var seen = new HashSet<(string?, string)>();
        foreach (var p in pens.Where(p => p.Block == null))
            foreach (var d in p.Dimensions)
            {
                if (!seen.Add((p.Viewport, d.Id)) || d.Strokes.Count == 0) continue;
                var take = new List<(Pen Pen, int I)>();
                var whole = true;
                foreach (var (a, b) in d.Strokes)
                {
                    var hit = index.TryGetValue((p.Viewport, Key(a, b)), out var l)
                        ? l.FirstOrDefault(x => !(o.Segments.GetValueOrDefault(x.Item1)?.Contains(x.Item2) ?? false) && !take.Contains(x)) : default;
                    if (hit.Item1 == null) { whole = false; break; }
                    take.Add(hit);
                }
                if (!whole) continue;
                foreach (var (pen, i) in take)
                {
                    if (!o.Segments.TryGetValue(pen, out var set)) o.Segments[pen] = set = [];
                    set.Add(i);
                }
                var mine = texts.GetValueOrDefault((p.Viewport, d.Id)) ?? [];
                foreach (var (_, t) in mine) o.TextsTaken.Add(t);
                o.Found.Add((d, [.. take.Select(x => (x.Pen, x.Pen.Segments[x.I]))], mine));
            }
        return o;
    }

    /// <summary>A pen in an element's frame (its texts left out: they stay loose).</summary>
    static Pen Local(Pen pen, PenFrame f)
    {
        var o = new Pen(pen.Layer, pen.Stroke, pen.Width, pen.Fill, pen.Dash) { Source = pen.Source };
        o.Segments.AddRange(pen.Segments.Select(s => (f.Local(s.A), f.Local(s.B))));
        o.Curves.AddRange(pen.Curves.Select(c => c.Map(f.Local)));
        o.Paths.AddRange(pen.Paths.Select(x => x.Map(f.Local)).OfType<PenPath>());
        o.Hatches.AddRange(pen.Hatches.Select(x => x.Map(f.Local)).OfType<PenHatch>());
        o.Loops.AddRange(pen.Loops.Select(l => (IReadOnlyList<Vec2>)l.Select(f.Local).ToList()));
        return o;
    }

    static string Hash(List<Pen> local)
    {
        static string R(double v) => ((long)Math.Round(v * 100)).ToString(CultureInfo.InvariantCulture);
        static string Pt(Vec2 p) => R(p.X) + "," + R(p.Y);
        static string Seg(Vec2 a, Vec2 b) { var (x, y) = (Pt(a), Pt(b)); return string.CompareOrdinal(x, y) <= 0 ? x + ";" + y : y + ";" + x; }
        var parts = new List<string>();
        foreach (var p in local)
        {
            var head = $"{p.Layer}|{p.Stroke}|{p.Fill}|{R(p.Width)}|{string.Join(",", p.Dash ?? [])}";
            parts.AddRange(p.Segments.Select(s => head + "|s|" + Seg(s.A, s.B)));
            parts.AddRange(p.Loops.Select(l => head + "|l|" + string.Join(";", l.Select(Pt))));
            parts.AddRange(p.Curves.Select(c => head + "|c|" + Pt(c.C) + Pt(c.M) + Pt(c.N) + R(c.T0) + R(c.Sweep)));
            parts.AddRange(p.Hatches.Select(h => head + "|h|" + h.Pattern + string.Join(";", h.Boundary.SelectMany(b => b.Pts).Select(Pt))));
        }
        parts.Sort(StringComparer.Ordinal);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", parts))));
    }

    /// <summary>
    /// Loops filled even-odd, as triangles: each outer loop with the holes directly inside it. A loop's depth is read at
    /// a point inside it (<see cref="Polygon2.InteriorPoint"/>), not at a vertex: two areas of one pen that share an edge
    /// (abutting walls of a material) put one's vertices on the other's boundary, which made it a hole of it and lost
    /// both fills. Only the loops whose bounds hold that point are tested.
    /// </summary>
    /// <param name="failed">Where the loops of an area that would not triangulate go (its outer loop, then its holes); null: dropped.</param>
    public static IEnumerable<(Vec2, Vec2, Vec2)> Triangles(List<IReadOnlyList<Vec2>> loops, List<Vec2[]>? failed = null)
    {
        var ls = loops.Where(l => l.Count >= 3).Select(l => l.ToArray()).ToList();
        var box = ls.Select(l => (X0: l.Min(p => p.X), Y0: l.Min(p => p.Y), X1: l.Max(p => p.X), Y1: l.Max(p => p.Y))).ToArray();
        var inner = ls.Select(l => Polygon2.InteriorPoint(l)).ToArray();
        bool Holds(int j, int i) => j != i && inner[i].X >= box[j].X0 && inner[i].X <= box[j].X1 && inner[i].Y >= box[j].Y0 && inner[i].Y <= box[j].Y1
            && Polygon2.Contains(ls[j], inner[i]);
        var depth = Enumerable.Range(0, ls.Count).Select(i => Enumerable.Range(0, ls.Count).Count(j => Holds(j, i))).ToArray();
        for (var i = 0; i < ls.Count; i++)
        {
            if (depth[i] % 2 != 0) continue;
            var holes = Enumerable.Range(0, ls.Count).Where(j => depth[j] == depth[i] + 1 && Holds(i, j)).ToList();
            var pts = new List<Vec3>();
            int[] Add(Vec2[] l) { var ids = new int[l.Length]; for (var k = 0; k < l.Length; k++) { ids[k] = pts.Count; pts.Add(new Vec3(l[k].X, l[k].Y, 0)); } return ids; }
            var outer = Add(ls[i]);
            var hs = holes.Select(j => Add(ls[j])).ToArray();
            IEnumerable<(int, int, int)> tris;
            try { tris = Triangulator.Face(pts, outer, hs, new Vec3(0, 0, 1)).ToList(); }
            catch (Exception) { failed?.Add(ls[i]); failed?.AddRange(holes.Select(j => ls[j])); continue; }
            foreach (var (a, b, c) in tris) yield return (new Vec2(pts[a].X, pts[a].Y), new Vec2(pts[b].X, pts[b].Y), new Vec2(pts[c].X, pts[c].Y));
        }
    }
}
