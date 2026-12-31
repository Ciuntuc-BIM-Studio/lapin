using System.Text.RegularExpressions;
using Lapin.Geometry;

namespace Lapin.Civil;

/// <summary>
/// Lines from survey codes (issue #293): <c>wall1 T</c> and <c>wall1 F</c> are wall 1, its top and its foot. The number tells one
/// line from another, the letter the top from the foot; the points of one join in the order they were shot, whatever was shot
/// between them. A code without both is no line: its points stay single, so a job coded another way comes in as before.
/// What looks like a mistake made in the field is listed for the user to judge (<see cref="Doubts"/>); no code is changed here.
/// </summary>
public static partial class LineCodes
{
    /// <summary>A line's code read: what it is of (wall), its number as typed without leading zeros, and whether it is the top.</summary>
    public readonly record struct Code(string Name, string Number, bool Top);

    /// <summary>A surveyed point, in the order of the job.</summary>
    public readonly record struct Shot(string Point, string Code, Vec3 At);

    /// <summary>A line; Label: its code as it is best written (<c>wall1 T</c>), the one way each line of a job is named by.</summary>
    public sealed record Line(Code Code, string Label, List<Shot> Shots);

    /// <summary>
    /// Something to look at before the lines are made. Kind: <c>near</c> (Point's code is not known but is close to Other),
    /// <c>single</c> (a line of one point), <c>unpaired</c> (a top without a foot, or the reverse), <c>upside</c> (Point, of the
    /// foot, is higher than the top there; Other is the top), <c>long</c> (the segment that ends at Point is far longer than its line's others),
    /// <c>crosses</c> (Line crosses Other, or itself, at the segment that ends at Point), <c>form</c> (Point's code has a line's name
    /// but not its number and letter, or not the space between them; Line is empty, Other a code that is well written), <c>clash</c>
    /// (said by <see cref="LineImport"/>: near Point, Line meets Other at another height, or itself, so the surface cannot hold both).
    /// </summary>
    public sealed record Doubt(string Kind, string Line, string Point, string? Other = null);

    /// <summary>A segment is long past this many times the middle one of its line.</summary>
    public const double LongBy = 4;

    /// <summary>A foot is compared with its top only where the top passes this near it in plan (m).</summary>
    public const double PairWithin = 3;

    /// <summary>A foot above its top by no more than this is the survey's own precision (m).</summary>
    public const double HeightNoise = 0.05;

    [GeneratedRegex(@"^(?<name>.*[^\d\s])\s*(?<number>\d+)\s+(?<letter>\p{L}+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Form();

    /// <summary>Reads a code; null when it is not a line's. The letters are the project's (T and F, T and P in Italian).</summary>
    public static Code? Read(string code, string top = "T", string foot = "F")
    {
        var m = Form().Match(code.Trim());
        if (!m.Success) return null;
        var letter = m.Groups["letter"].Value;
        var isTop = SurveyCodes.Same.Equals(letter, top);
        if (!isTop && !SurveyCodes.Same.Equals(letter, foot)) return null;
        var number = m.Groups["number"].Value.TrimStart('0');
        return new Code(m.Groups["name"].Value, number.Length == 0 ? "0" : number, isTop);
    }

    /// <summary>The lines of a job, each with its points in the order shot, in the order the lines begin.</summary>
    public static List<Line> Lines(IEnumerable<Shot> shots, string top = "T", string foot = "F")
    {
        var o = new List<Line>();
        var at = new Dictionary<(string, string, bool), Line>();
        foreach (var s in shots)
        {
            if (Read(s.Code, top, foot) is not { } c) continue;
            var key = (c.Name.ToUpperInvariant(), c.Number, c.Top);
            if (!at.TryGetValue(key, out var line)) { at[key] = line = new Line(c, $"{c.Name}{c.Number} {(c.Top ? top : foot)}", []); o.Add(line); }
            line.Shots.Add(s);
        }
        return o;
    }

    /// <summary>
    /// What to look at in a job's lines. <paramref name="known"/>: the names the project's table has; a name it does not have is
    /// compared with them, and with those the job itself uses for more points.
    /// </summary>
    public static List<Doubt> Doubts(IReadOnlyList<Line> lines, IReadOnlyCollection<string> known)
    {
        var o = new List<Doubt>();
        var shot = lines.GroupBy(l => l.Code.Name, SurveyCodes.Same).ToDictionary(g => g.Key, g => g.Sum(l => l.Shots.Count), SurveyCodes.Same);
        foreach (var l in lines)
        {
            if (!known.Contains(l.Code.Name, SurveyCodes.Same)
                && known.Concat(shot.Where(x => x.Value > shot[l.Code.Name]).OrderByDescending(x => x.Value).Select(x => x.Key))
                    .FirstOrDefault(k => OneApart(k.ToUpperInvariant(), l.Code.Name.ToUpperInvariant())) is { } close)
                o.Add(new Doubt("near", l.Label, l.Shots[0].Point, close));
            if (l.Shots.Count == 1) o.Add(new Doubt("single", l.Label, l.Shots[0].Point));
            var pair = lines.FirstOrDefault(x => x.Code.Top != l.Code.Top && Pair(x, l));
            if (pair == null) o.Add(new Doubt("unpaired", l.Label, l.Shots[0].Point));
            else if (!l.Code.Top)
                foreach (var s in l.Shots)
                    if (HeightNear(pair, s.At.Xy, PairWithin) is { } z && s.At.Z > z + HeightNoise) o.Add(new Doubt("upside", l.Label, s.Point, pair.Label));
            var lengths = Segments(l).Select(s => (s.B - s.A).Length).ToList();
            if (lengths.Count >= 3)
            {
                var middle = lengths.Order().ElementAt((lengths.Count - 1) / 2);
                for (var i = 0; i < lengths.Count; i++)
                    if (lengths[i] > LongBy * middle && middle > 0) o.Add(new Doubt("long", l.Label, l.Shots[i + 1].Point));
            }
        }
        // A wall's top and foot run over one another in plan: they are never said to cross.
        for (var i = 0; i < lines.Count; i++)
        {
            var a = Segments(lines[i]).ToList();
            for (var p = 0; p < a.Count; p++)
                for (var q = 0; q < p - 1; q++)
                    if (Cross(a[p], a[q])) { o.Add(new Doubt("crosses", lines[i].Label, lines[i].Shots[p + 1].Point, lines[i].Label)); break; }
            for (var j = 0; j < i; j++)
            {
                if (Pair(lines[i], lines[j])) continue;
                var b = Segments(lines[j]).ToList();
                var hit = a.FindIndex(s => b.Any(t => Cross(s, t)));
                if (hit >= 0) o.Add(new Doubt("crosses", lines[i].Label, lines[i].Shots[hit + 1].Point, lines[j].Label));
            }
        }
        return o;
    }

    /// <summary>The codes that have a known line's name but are not written as a line's: <c>wall T</c>, <c>wall1</c>, <c>wall1T</c>. The bare name is a code of its own.</summary>
    public static List<Doubt> Misshapen(IEnumerable<(string Point, string Code)> points, IReadOnlyCollection<string> names, string top = "T", string foot = "F")
    {
        var o = new List<Doubt>();
        foreach (var (point, code) in points)
        {
            var c = code.Trim();
            if (Read(c, top, foot) != null) continue;
            if (names.FirstOrDefault(n => c.Length > n.Length && c.StartsWith(n, StringComparison.OrdinalIgnoreCase) && Rest(c[n.Length..])) is { } name)
                o.Add(new Doubt("form", "", point, $"{name}1 {top}"));
        }
        return o;

        bool Rest(string r)
        {
            r = r.Trim();
            var letter = r.TrimStart([.. "0123456789"]).Trim();
            return r.Length > 0 && (letter.Length == 0 || SurveyCodes.Same.Equals(letter, top) || SurveyCodes.Same.Equals(letter, foot));
        }
    }

    /// <summary>A line of points that has no code (a breakline there already), to compare others with.</summary>
    public static Line Of(IEnumerable<Vec3> pts) => new(default, "", [.. pts.Select(p => new Shot("", "", p))]);

    /// <summary>
    /// Whether two lines cross in plan, or touch (a point of one within 1 cm of the other), at heights further apart than the survey's
    /// own precision: no surface holds both. At one height they may: a kerb across another, two walls shot at the corner they share.
    /// </summary>
    public static bool Clash(Line a, Line b) => ClashAt(a, b) != null;

    /// <summary>The point near which two lines clash (<see cref="Clash"/>); null when they do not.</summary>
    public static string? ClashAt(Line a, Line b)
    {
        for (var i = 0; i + 1 < a.Shots.Count; i++)
            for (var j = 0; j + 1 < b.Shots.Count; j++)
                if (Cross((a.Shots[i].At.Xy, a.Shots[i + 1].At.Xy), (b.Shots[j].At.Xy, b.Shots[j + 1].At.Xy))
                    && Math.Abs(Gap(a.Shots[i].At, a.Shots[i + 1].At, b.Shots[j].At, b.Shots[j + 1].At)) > HeightNoise) return a.Shots[i + 1].Point;
        return Resting(a, b) ?? Resting(b, a);
    }

    /// <summary>Whether two lines cross in plan at any height, or touch at different ones.</summary>
    public static bool Meet(Line a, Line b) => Segments(a).Any(s => Segments(b).Any(t => Cross(s, t))) || Rests(a, b) || Rests(b, a);

    static bool Rests(Line a, Line b) => Resting(a, b) != null;

    /// <summary>The first point of a line that is on another at another height.</summary>
    static string? Resting(Line a, Line b)
    {
        foreach (var p in a.Shots)
            if (HeightNear(b, p.At.Xy, 0.01) is { } z && Math.Abs(p.At.Z - z) > HeightNoise) return p.Point;
        return null;
    }

    /// <summary>The height between two segments where they cross in plan.</summary>
    static double Gap(Vec3 a0, Vec3 a1, Vec3 b0, Vec3 b1)
    {
        var (da, db) = (a1.Xy - a0.Xy, b1.Xy - b0.Xy);
        var den = Vec2.Cross(da, db);
        var t = Vec2.Cross(b0.Xy - a0.Xy, db) / den;
        var u = Vec2.Cross(b0.Xy - a0.Xy, da) / den;
        return a0.Z + t * (a1.Z - a0.Z) - (b0.Z + u * (b1.Z - b0.Z));
    }

    /// <summary>Whether a line crosses itself in plan, or comes back to touch itself at another height; one closed on its first point does not.</summary>
    public static bool CrossesItself(Line l) => SelfAt(l) != null;

    /// <summary>The point near which a line meets itself (<see cref="CrossesItself"/>); null when it does not.</summary>
    public static string? SelfAt(Line l)
    {
        var s = Segments(l).ToList();
        for (var p = 0; p < l.Shots.Count; p++)
            for (var i = 0; i < s.Count; i++)
                if (i != p && i != p - 1 && HeightNear(l with { Shots = [l.Shots[i], l.Shots[i + 1]] }, l.Shots[p].At.Xy, 0.01) is { } z && Math.Abs(l.Shots[p].At.Z - z) > HeightNoise) return l.Shots[p].Point;
        for (var i = 0; i < s.Count; i++)
            for (var j = 0; j + 1 < i; j++)
                if (Cross(s[i], s[j])) return l.Shots[i + 1].Point;
        return null;
    }

    /// <summary>Whether two lines are of one wall: the same name and number.</summary>
    public static bool Pair(Line a, Line b) => a.Code.Number == b.Code.Number && SurveyCodes.Same.Equals(a.Code.Name, b.Code.Name);

    static IEnumerable<(Vec2 A, Vec2 B)> Segments(Line l) => l.Shots.Zip(l.Shots.Skip(1), (a, b) => (a.At.Xy, b.At.Xy));

    /// <summary>A line's height where it passes nearest a point in plan; null when it is not near.</summary>
    static double? HeightNear(Line l, Vec2 p, double within)
    {
        double? z = null;
        var best = within;
        for (var i = 0; i < l.Shots.Count; i++)
        {
            var a = l.Shots[i].At;
            var b = i + 1 < l.Shots.Count ? l.Shots[i + 1].At : a;
            var d = b.Xy - a.Xy;
            var len2 = d.X * d.X + d.Y * d.Y;
            var t = len2 > 0 ? Math.Clamp(((p.X - a.X) * d.X + (p.Y - a.Y) * d.Y) / len2, 0, 1) : 0;
            var far = (p - new Vec2(a.X + t * d.X, a.Y + t * d.Y)).Length;
            if (far <= best) (best, z) = (far, a.Z + t * (b.Z - a.Z));
        }
        return z;
    }

    /// <summary>Two segments crossing inside both; touching at an end is no crossing (walls meet at a corner).</summary>
    static bool Cross((Vec2 A, Vec2 B) s, (Vec2 A, Vec2 B) t)
    {
        static double Side(Vec2 a, Vec2 b, Vec2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
        return Side(s.A, s.B, t.A) * Side(s.A, s.B, t.B) < 0 && Side(t.A, t.B, s.A) * Side(t.A, t.B, s.B) < 0;
    }

    /// <summary>Whether one typing slip parts two names: a letter missing, added or changed, or two next to each other swapped.</summary>
    static bool OneApart(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        var (x, y) = (a[i..], b[i..]);
        if (x.Length == y.Length)
            return x.Length > 0 && (x[1..] == y[1..] || x.Length > 1 && x[0] == y[1] && x[1] == y[0] && x[2..] == y[2..]);
        return x.Length > y.Length ? x[1..] == y : y[1..] == x;
    }
}
