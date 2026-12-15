using System.Globalization;
using System.Text;

namespace Lapin.Platform;

/// <summary>
/// A quantity's dimension (docs/plan-python-notebook-2.md §5.1, decision 3506): the exponents of length, mass, time, electric
/// current, temperature and plane angle. An angle is kept as a kind of its own so <c>30° + 2 m</c> fails and <c>sin</c> knows
/// degrees from radians; it drops out where an angle multiplies another quantity (θ·L is a length, as radians are numbers).
/// </summary>
public readonly struct Dim : IEquatable<Dim>
{
    public readonly double L, M, T, I, K, A;

    public Dim(double l, double m, double t, double i, double k, double a) { L = l; M = m; T = t; I = i; K = k; A = a; }

    public static readonly Dim None = default;
    public static readonly Dim Length = new(1, 0, 0, 0, 0, 0);
    public static readonly Dim Mass = new(0, 1, 0, 0, 0, 0);
    public static readonly Dim Time = new(0, 0, 1, 0, 0, 0);
    public static readonly Dim Current = new(0, 0, 0, 1, 0, 0);
    public static readonly Dim Temperature = new(0, 0, 0, 0, 1, 0);
    public static readonly Dim Angle = new(0, 0, 0, 0, 0, 1);
    public static readonly Dim Force = new(1, 1, -2, 0, 0, 0);
    public static readonly Dim Pressure = new(-1, 1, -2, 0, 0, 0);
    public static readonly Dim Energy = new(2, 1, -2, 0, 0, 0);
    public static readonly Dim Power = new(2, 1, -3, 0, 0, 0);

    public static Dim operator *(Dim a, Dim b) => new(a.L + b.L, a.M + b.M, a.T + b.T, a.I + b.I, a.K + b.K, a.A + b.A);
    public static Dim operator /(Dim a, Dim b) => new(a.L - b.L, a.M - b.M, a.T - b.T, a.I - b.I, a.K - b.K, a.A - b.A);
    public Dim Pow(double p) => new(Clean(L * p), Clean(M * p), Clean(T * p), Clean(I * p), Clean(K * p), Clean(A * p));
    static double Clean(double x) => Math.Abs(x - Math.Round(x)) < 1e-9 ? Math.Round(x) : x;

    /// <summary>A pure number: every exponent zero.</summary>
    public bool IsNone => Equals(None);
    /// <summary>Only an angle (rad, °), to some power.</summary>
    public bool IsAngleOnly => A != 0 && new Dim(L, M, T, I, K, 0).IsNone;
    /// <summary>The same dimension without its angle.</summary>
    public Dim WithoutAngle => new(L, M, T, I, K, 0);
    /// <summary>Whether every exponent is a whole number.</summary>
    public bool Whole => new[] { L, M, T, I, K, A }.All(x => Math.Abs(x - Math.Round(x)) < 1e-9);

    public bool Equals(Dim o) => Near(L, o.L) && Near(M, o.M) && Near(T, o.T) && Near(I, o.I) && Near(K, o.K) && Near(A, o.A);
    static bool Near(double a, double b) => Math.Abs(a - b) < 1e-9;
    public override bool Equals(object? obj) => obj is Dim d && Equals(d);
    public override int GetHashCode() => HashCode.Combine(Math.Round(L, 6), Math.Round(M, 6), Math.Round(T, 6), Math.Round(I, 6), Math.Round(K, 6), Math.Round(A, 6));
    public static bool operator ==(Dim a, Dim b) => a.Equals(b);
    public static bool operator !=(Dim a, Dim b) => !a.Equals(b);
    public override string ToString() => CalcUnits.KindOf(this);
}

/// <summary>One unit Lapin reads: its symbol, its size in SI and its dimension (<c>kN</c>: 1000, force).</summary>
public sealed record UnitDef(string Symbol, double Factor, Dim Dim)
{
    /// <summary>A unit of a pure number (%, ‰): it is kept only while nothing else carries a unit.</summary>
    public bool Plain => Dim.IsNone;
}

/// <summary>
/// A unit as a product of units with exponents (<c>kN/m²</c> is kN¹·m⁻²): how a value is shown. A value is always held in
/// SI; its unit is only how it is written, derived from what it was made of (<c>kN/m · m²</c> → <c>kN·m</c>, written
/// <c>kNm</c>) or asked for (<c>| kNm</c>).
/// </summary>
public sealed class UnitProduct
{
    public readonly IReadOnlyList<(UnitDef Unit, double Exp)> Atoms;

    public UnitProduct(IEnumerable<(UnitDef Unit, double Exp)> atoms) => Atoms = atoms.Where(a => Math.Abs(a.Exp) > 1e-9).ToList();

    public static readonly UnitProduct One = new([]);

    public bool IsEmpty => Atoms.Count == 0;
    public double Factor => Atoms.Aggregate(1.0, (f, a) => f * Math.Pow(a.Unit.Factor, a.Exp));
    public Dim Dim => Atoms.Aggregate(Dim.None, (d, a) => d * a.Unit.Dim.Pow(a.Exp));

    /// <summary>
    /// Two units multiplied: the same symbol adds its exponents, a unit of the same dimension as one already there is written as
    /// that one (<c>m · cm</c> is m²), what cancels goes; a plain unit (%) stays only alone.
    /// </summary>
    public UnitProduct Times(UnitProduct b, double sign = 1)
    {
        var o = Atoms.Select(a => (a.Unit, a.Exp)).ToList();
        foreach (var (u, e0) in b.Atoms)
        {
            var e = e0 * sign;
            var k = o.FindIndex(a => a.Unit.Symbol == u.Symbol);
            if (k < 0 && !u.Plain) k = o.FindIndex(a => !a.Unit.Plain && a.Unit.Dim == u.Dim);
            if (k >= 0) o[k] = (o[k].Unit, o[k].Exp + e);
            else o.Add((u, e));
        }
        var r = o.Where(a => Math.Abs(a.Exp) > 1e-9).ToList();
        if (r.Any(a => !a.Unit.Plain)) r = r.Where(a => !a.Unit.Plain).ToList();
        return new UnitProduct(r);
    }

    public UnitProduct Pow(double p) => new(Atoms.Select(a => (a.Unit, a.Exp * p)));

    /// <summary>The unit without its angles (an angle times a length is a length).</summary>
    public UnitProduct WithoutAngle => new(Atoms.Where(a => !a.Unit.Dim.IsAngleOnly));

    /// <summary>As written: <c>kN/m²</c>, <c>W/(m·K)</c>, <c>kNm</c> (a force times metres written together), exponents as superscripts.</summary>
    public override string ToString() => Write(superscripts: true);

    /// <summary>Written with <c>^</c> for exponents instead of superscripts (<c>kN/m^2</c>).</summary>
    public string Write(bool superscripts)
    {
        var atoms = Atoms.ToList();
        // A force times metres is written as one (kNm, Nm, MNm), as engineers write a moment.
        var force = atoms.FindIndex(a => a.Unit.Symbol is "N" or "kN" or "MN" && a.Exp == 1);
        var metre = atoms.FindIndex(a => a.Unit.Symbol == "m" && a.Exp == 1);
        string? joined = force >= 0 && metre >= 0 ? atoms[force].Unit.Symbol + "m" : null;
        var num = new List<string>();
        var den = new List<string>();
        for (var i = 0; i < atoms.Count; i++)
        {
            if (joined != null && (i == force || i == metre))
            {
                if (i == Math.Min(force, metre)) num.Add(joined);
                continue;
            }
            var (u, e) = atoms[i];
            if (e > 0) num.Add(u.Symbol + Exponent(e, superscripts));
            else den.Add(u.Symbol + Exponent(-e, superscripts));
        }
        var top = num.Count > 0 ? string.Join("·", num) : den.Count > 0 ? "1" : "";
        if (den.Count == 0) return top;
        return top + "/" + (den.Count > 1 ? "(" + string.Join("·", den) + ")" : den[0]);
    }

    static string Exponent(double e, bool superscripts)
    {
        if (Math.Abs(e - 1) < 1e-9) return "";
        var t = CalcUnits.Number(e);
        return superscripts && Math.Abs(e - Math.Round(e)) < 1e-9 ? CalcUnits.Superscript(t) : "^" + t;
    }
}

/// <summary>
/// The units a calculation reads (docs/plan-python-notebook-2.md §5.1, decision 3506): SI and the common building and
/// structural ones, their symbols case-sensitive (<c>MPa</c>, not <c>mpa</c>). A unit written after a number
/// (<c>6.0 m</c>, <c>12 kN/m</c>, <c>2.5 kN/m²</c>, <c>30°</c>, <c>5 %</c>) or after a bar (<c>| kNm</c>) is read by
/// <see cref="TryRead"/>: symbols joined by <c>·</c>, <c>*</c> or <c>/</c> (what follows a <c>/</c> is all under it, as
/// <c>J/kg·K</c> is J/(kg·K)), brackets, exponents as superscripts (<c>m²</c>), <c>^2</c> or digits right after a symbol (<c>m2</c>).
/// </summary>
public static class CalcUnits
{
    static readonly Dim L = Dim.Length, Mk = Dim.Mass, S = Dim.Time, F = Dim.Force, P = Dim.Pressure, E = Dim.Energy, W = Dim.Power;

    static readonly UnitDef[] Table =
    [
        new("m", 1, L), new("km", 1000, L), new("dm", 0.1, L), new("cm", 0.01, L), new("mm", 0.001, L), new("µm", 1e-6, L), new("um", 1e-6, L),
        new("ha", 1e4, L * L),
        new("kg", 1, Mk), new("g", 0.001, Mk), new("t", 1000, Mk),
        new("s", 1, S), new("min", 60, S), new("h", 3600, S),
        new("N", 1, F), new("daN", 10, F), new("kN", 1000, F), new("MN", 1e6, F), new("kgf", 9.80665, F), new("tf", 9806.65, F),
        new("Pa", 1, P), new("kPa", 1000, P), new("MPa", 1e6, P), new("GPa", 1e9, P), new("bar", 1e5, P),
        new("Nm", 1, E), new("kNm", 1000, E), new("MNm", 1e6, E),
        new("J", 1, E), new("kJ", 1000, E), new("MJ", 1e6, E), new("Wh", 3600, E), new("kWh", 3.6e6, E),
        new("W", 1, W), new("kW", 1000, W), new("MW", 1e6, W),
        new("Hz", 1, Dim.None / S),
        new("K", 1, Dim.Temperature), new("°C", 1, Dim.Temperature),
        new("rad", 1, Dim.Angle), new("°", Math.PI / 180, Dim.Angle), new("deg", Math.PI / 180, Dim.Angle),
        new("%", 0.01, Dim.None), new("‰", 0.001, Dim.None),
    ];

    static readonly Dictionary<string, UnitDef> BySymbol = Table.ToDictionary(u => u.Symbol, StringComparer.Ordinal);

    /// <summary>Every unit symbol Lapin reads (for the help and the tests).</summary>
    public static IReadOnlyCollection<string> Symbols => BySymbol.Keys;

    /// <summary>A unit by its symbol, or null.</summary>
    public static UnitDef? Find(string symbol) => BySymbol.GetValueOrDefault(symbol);

    const string Supers = "⁰¹²³⁴⁵⁶⁷⁸⁹";

    /// <summary>A number's digits as superscripts (<c>-2</c> → <c>⁻²</c>); what has none stays as it is.</summary>
    public static string Superscript(string s)
    {
        var b = new StringBuilder();
        foreach (var c in s)
            b.Append(c switch { >= '0' and <= '9' => Supers[c - '0'], '-' => '⁻', '+' => '⁺', '(' => '⁽', ')' => '⁾', '.' => '·', _ => c });
        return b.ToString();
    }

    /// <summary>Whether every character of <paramref name="s"/> has a superscript (digits, signs, brackets).</summary>
    public static bool HasSuperscript(string s) => s.Length > 0 && s.All(c => char.IsAsciiDigit(c) || c is '-' or '+' or '(' or ')');

    /// <summary>A superscript digit's value, or -1.</summary>
    public static int SuperDigit(char c) => c switch { '⁰' => 0, '¹' => 1, '²' => 2, '³' => 3, '⁴' => 4, '⁵' => 5, '⁶' => 6, '⁷' => 7, '⁸' => 8, '⁹' => 9, _ => -1 };

    public static string Number(double x) => x.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Whether a unit's symbol may start at <paramref name="c"/>: a letter, µ, °, % or ‰.</summary>
    public static bool StartsUnit(char c) => char.IsLetter(c) || c is '°' or '%' or '‰' or 'µ';

    /// <summary>
    /// A unit written at <paramref name="i"/> of <paramref name="s"/>, read as far as it goes; null (and <paramref name="i"/>
    /// unmoved) when none starts there. <paramref name="spaced"/>: spaces may stand between its symbols and operators (after a
    /// bar); otherwise a <c>/</c> or a <c>·</c> belongs to the unit only when written tight (<c>12 kN/m</c>, not <c>12 kN / h</c>,
    /// which divides by h).
    /// </summary>
    public static UnitProduct? TryRead(string s, ref int i, bool spaced)
    {
        var save = i;
        var r = ReadProduct(s, ref i, spaced, 0);
        if (r == null) i = save;
        return r;
    }

    static void Space(string s, ref int i, bool spaced) { if (spaced) while (i < s.Length && s[i] is ' ' or '\t') i++; }

    static UnitProduct? ReadProduct(string s, ref int i, bool spaced, int depth)
    {
        if (depth > 8) return null;
        var first = ReadFactor(s, ref i, spaced, depth);
        if (first == null) return null;
        var acc = first;
        var under = false;
        while (true)
        {
            var save = i;
            Space(s, ref i, spaced);
            if (i >= s.Length) { i = save; break; }
            var op = s[i];
            if (op is not ('/' or '·' or '*' or '×' or '⋅')) { i = save; break; }
            i++;
            Space(s, ref i, spaced);
            var next = ReadFactor(s, ref i, spaced, depth);
            if (next == null) { i = save; break; }
            if (op == '/') under = true;
            acc = acc.Times(next, under ? -1 : 1);
        }
        return acc;
    }

    static UnitProduct? ReadFactor(string s, ref int i, bool spaced, int depth)
    {
        if (i >= s.Length) return null;
        UnitProduct? u;
        var start = i;
        if (s[i] == '(')
        {
            i++;
            Space(s, ref i, true);
            u = ReadProduct(s, ref i, true, depth + 1);
            Space(s, ref i, true);
            if (u == null || i >= s.Length || s[i] != ')') { i = start; return null; }
            i++;
        }
        else
        {
            if (!StartsUnit(s[i])) return null;
            // The longest symbol that is a unit: letters (and °, µ), or one of %, ‰, °.
            var j = i;
            if (s[j] is '%' or '‰') j++;
            else
            {
                if (s[j] == '°') j++;
                while (j < s.Length && (char.IsLetter(s[j]) || s[j] == 'µ')) j++;
            }
            var word = s[i..j];
            var def = Find(word);
            if (def == null) return null;
            i = j;
            u = new UnitProduct([(def, 1)]);
        }
        // An exponent: superscripts (⁻² too), ^n or ^-n, or digits right after a symbol (m2, mm4).
        if (i < s.Length && (SuperDigit(s[i]) >= 0 || s[i] == '⁻'))
        {
            var neg = s[i] == '⁻';
            if (neg) i++;
            var n = 0; var any = false;
            while (i < s.Length && SuperDigit(s[i]) is var d and >= 0) { n = n * 10 + d; i++; any = true; }
            if (!any) { i = start; return null; }
            u = u.Pow(neg ? -n : n);
        }
        else if (i < s.Length && s[i] == '^')
        {
            var j = i + 1;
            var paren = j < s.Length && s[j] == '(';
            if (paren) j++;
            var k = j;
            if (k < s.Length && s[k] is '-' or '−') k++;
            while (k < s.Length && (char.IsAsciiDigit(s[k]) || s[k] == '.')) k++;
            var text = s[j..k].Replace('−', '-');
            if (paren) { if (k < s.Length && s[k] == ')') k++; else return u; }
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var e)) { u = u.Pow(e); i = k; }
        }
        else if (i < s.Length && char.IsAsciiDigit(s[i]) && start < i && char.IsLetter(s[i - 1]))
        {
            var k = i;
            while (k < s.Length && char.IsAsciiDigit(s[k])) k++;
            // m2 is m², but m2.5 is not a unit.
            if (k >= s.Length || s[k] != '.') { u = u.Pow(int.Parse(s[i..k], CultureInfo.InvariantCulture)); i = k; }
        }
        return u;
    }

    /// <summary>A whole text as a unit (<c>kN/m²</c>, <c>kNm</c>, <c>W/(m·K)</c>), or null.</summary>
    public static UnitProduct? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim();
        var i = 0;
        var u = TryRead(t, ref i, spaced: true);
        return u != null && i == t.Length ? u : null;
    }

    static readonly (Dim Dim, string Kind)[] Kinds =
    [
        (Dim.None, "a number"), (Dim.Length, "a length"), (Dim.Length * Dim.Length, "an area"), (Dim.Length.Pow(3), "a volume"),
        (Dim.Length.Pow(4), "a second moment of area"), (Dim.Mass, "a mass"), (Dim.Time, "a time"), (Dim.Force, "a force"),
        (Dim.Pressure, "a pressure or stress"), (Dim.Energy, "a moment or energy"), (Dim.Power, "a power"),
        (Dim.Force / Dim.Length, "a force per length"), (Dim.Force / Dim.Length.Pow(3), "a weight per volume"),
        (Dim.Mass / Dim.Length.Pow(3), "a density"), (Dim.Temperature, "a temperature"), (Dim.Angle, "an angle"),
        (Dim.Energy / Dim.Length, "a moment per length"), (Dim.Length / Dim.Time, "a speed"), (Dim.None / Dim.Time, "a frequency"),
    ];

    /// <summary>What a dimension is, in words (<c>a force</c>), else its SI unit (<c>kg·m/s³</c>).</summary>
    public static string KindOf(Dim d)
    {
        foreach (var (k, name) in Kinds) if (k == d) return name;
        return "in " + SiUnit(d);
    }

    static readonly string[] Preferred = ["m", "kg", "s", "N", "Pa", "Nm", "W", "K", "rad", "Hz"];

    /// <summary>
    /// The SI unit a dimension is written in when nothing says another: a unit of its own (<c>N</c>, <c>Pa</c>, <c>Nm</c>),
    /// metres to a power (<c>m⁴</c>), newtons over metres (<c>N/m</c>, <c>N/m³</c>), else the base units (<c>kg·m/s³</c>).
    /// </summary>
    public static UnitProduct SiUnit(Dim d)
    {
        if (d.IsNone) return UnitProduct.One;
        foreach (var sym in Preferred) if (BySymbol[sym].Dim == d) return new UnitProduct([(BySymbol[sym], 1)]);
        if (new Dim(0, d.M, d.T, d.I, d.K, d.A).IsNone) return new UnitProduct([(BySymbol["m"], d.L)]);
        if (d.M != 0 && Math.Abs(d.T + 2 * d.M) < 1e-9 && d.I == 0 && d.K == 0 && d.A == 0)
            return new UnitProduct([(BySymbol["N"], d.M), (BySymbol["m"], d.L - d.M)]);
        var atoms = new List<(UnitDef, double)>();
        if (d.M != 0) atoms.Add((BySymbol["kg"], d.M));
        if (d.L != 0) atoms.Add((BySymbol["m"], d.L));
        if (d.T != 0) atoms.Add((BySymbol["s"], d.T));
        if (d.I != 0) atoms.Add((new UnitDef("A", 1, Dim.Current), d.I));
        if (d.K != 0) atoms.Add((BySymbol["K"], d.K));
        if (d.A != 0) atoms.Add((BySymbol["rad"], d.A));
        return new UnitProduct(atoms);
    }
}

/// <summary>A value with its dimension, held in SI, and the unit it is shown in.</summary>
public readonly record struct UnitValue(double Si, Dim Dim, UnitProduct Unit)
{
    public static UnitValue Plain(double v) => new(v, Dim.None, UnitProduct.One);

    /// <summary>The unit it is shown in: its own when that unit is of its dimension, else the SI one.</summary>
    public UnitProduct Shown => Unit is { IsEmpty: false } u && u.Dim == Dim ? u : CalcUnits.SiUnit(Dim);

    /// <summary>Its value in the unit it is shown in.</summary>
    public double Value => Si / Shown.Factor;
}
