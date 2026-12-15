using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Lapin.Platform;

/// <summary>A calculation line that does not read or does not compute, and where (0-based, in the line).</summary>
public sealed class CalcException(string message, int at) : Exception(message)
{
    public int At { get; } = at;
}

/// <summary>One piece of a line as shown: a name, a number, a unit, an operator, a function, an exponent (<c>sup</c>) or text.</summary>
public readonly record struct CalcPart(string T, string S)
{
    public JsonObject ToJson() => new() { ["t"] = T, ["s"] = S };
}

/// <summary>
/// Calculation lines (docs/plan-python-notebook-2.md §5.1, decision 3506): the notebook's <c># %% [calc]</c> cells, one
/// assignment per line as in CalcPAD and EngineeringPAD (<c>L = 6.0 m</c>, <c>q = 12 kN/m</c>, <c>M = q·L²/8</c>), shown with
/// their values put in: <c>M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm</c>.
/// <para>
/// The language is the formulas' own (<see cref="Expr"/>: the same operators, precedence and functions, angles in degrees for a
/// plain number), with units added (<see cref="CalcUnits"/>): a number may carry one (<c>6.0 m</c>, <c>30°</c>, <c>5 %</c>), a sum
/// of two quantities of different kinds fails with both named, a value is held in SI and shown in the unit it was made of or
/// in one asked for after a bar (<c>M = q·L²/8 | kNm</c>; <c>-&gt;</c> and <c>→</c> as well). Unicode and ASCII both read:
/// <c>·</c> <c>×</c> or <c>*</c>, <c>²</c> or <c>^2</c>, <c>√x</c> or <c>sqrt(x)</c>, <c>−</c>, <c>≤ ≥ ≠</c>, <c>π</c>. A word that
/// names no value but is a unit stands for one of it (<c>Lp · m</c> gives a plain number from Python metres).
/// </para>
/// <para>
/// Units live in calculation lines only: parameter formulas, live text (<c>{= …}</c>), schedules and drafting tables go on
/// through <see cref="Expr"/> unchanged, and a formula without units gives here what it gives there (tested on the same cases).
/// A line starting with <c>#</c> (or a quote) is a note shown as text; <c># …</c> after a formula is its comment; a line without
/// <c>=</c> is a formula shown with its value.
/// </para>
/// </summary>
public static class CalcLines
{
    public const int MaxLines = 1000;

    static readonly string[] Functions =
    [
        "min", "max", "abs", "round", "floor", "ceil", "sqrt", "sin", "cos", "tan", "atan2", "if", "clamp", "sum", "average", "count",
    ];

    /// <summary>A name a line defines or reads: a letter or <c>_</c>, then letters, digits and <c>_</c> (Greek too: <c>σ_Ed</c>).</summary>
    public static bool IsName(string? s) =>
        s is { Length: > 0 and <= 100 } && (char.IsLetter(s[0]) || s[0] == '_') && s.All(c => char.IsLetterOrDigit(c) || c == '_')
        && !Functions.Contains(s.ToLowerInvariant()) && !IsPi(s) && s.ToLowerInvariant() is not ("true" or "false" or "and" or "or" or "not");

    static bool IsPi(string s) => s == "π" || s.Equals("pi", StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------------ the tree

    abstract record Node(int At);
    sealed record Num(int At, double Value, string Text, UnitProduct? Unit, string? UnitText, bool Tight = false) : Node(At);
    sealed record Name(int At, string Id) : Node(At);
    sealed record Paren(int At, Node Inner) : Node(At);
    sealed record Unary(int At, string Op, Node X) : Node(At);
    sealed record Binary(int At, string Op, Node A, Node B, bool Super = false) : Node(At);
    sealed record Call(int At, string Fn, IReadOnlyList<Node> Args, bool Root = false) : Node(At);

    sealed class Parser(string s, int offset)
    {
        int i;
        int depth;

        CalcException Err(string m, int at) => new(m, offset + at);

        void Skip() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        bool Eat(string tok)
        {
            Skip();
            if (string.CompareOrdinal(s, i, tok, 0, tok.Length) != 0) return false;
            if (char.IsLetter(tok[0]) && i + tok.Length < s.Length && (char.IsLetterOrDigit(s[i + tok.Length]) || s[i + tok.Length] is '_' or '.')) return false;
            i += tok.Length;
            return true;
        }

        bool Peek(string tok) { var save = i; var ok = Eat(tok); i = save; return ok; }

        // The formulas' precedence (Expr): or < and < comparison < + - < * / % < ^ (right) < unary; Unicode spellings beside.
        static readonly (string Op, int Prec, bool Right, string Canon)[] Ops =
        [
            ("or", 1, false, "or"), ("and", 2, false, "and"),
            ("<=", 3, false, "<="), (">=", 3, false, ">="), ("==", 3, false, "=="), ("!=", 3, false, "!="),
            ("≤", 3, false, "<="), ("≥", 3, false, ">="), ("≠", 3, false, "!="), ("<", 3, false, "<"), (">", 3, false, ">"),
            ("+", 5, false, "+"), ("-", 5, false, "-"), ("−", 5, false, "-"),
            ("*", 6, false, "*"), ("·", 6, false, "*"), ("×", 6, false, "*"), ("⋅", 6, false, "*"), ("/", 6, false, "/"), ("÷", 6, false, "/"), ("%", 6, false, "%"),
            ("^", 7, true, "^"),
        ];

        public Node Parse()
        {
            var n = Expression(0);
            Skip();
            if (i < s.Length) throw Err(s[i] == '&' ? "A calculation line has no texts to join: write text as a note (# …)." : $"„{s[i]}” cannot stand here.", i);
            return n;
        }

        Node Expression(int minPrec)
        {
            if (++depth > Expr.MaxDepth) throw Err("The formula nests too deep.", i);
            var left = UnaryNode();
            while (true)
            {
                Skip();
                // An exponent written as a superscript (L², m⁻¹): ^ with its number.
                if (minPrec <= 7 && i < s.Length && (CalcUnits.SuperDigit(s[i]) >= 0 || s[i] == '⁻'))
                {
                    var at = i;
                    var neg = s[i] == '⁻';
                    if (neg) i++;
                    var n = 0; var any = false;
                    while (i < s.Length && CalcUnits.SuperDigit(s[i]) is var d and >= 0) { n = n * 10 + d; i++; any = true; }
                    if (!any) throw Err("An exponent's digits are missing.", at);
                    var e = neg ? -n : n;
                    left = new Binary(at, "^", left, new Num(at, e, e.ToString(CultureInfo.InvariantCulture), null, null), Super: true);
                    continue;
                }
                var op = Ops.FirstOrDefault(b => b.Prec >= minPrec && Peek(b.Op));
                if (op.Op == null) break;
                Skip();
                var opAt = i;
                Eat(op.Op);
                var right = Expression(op.Right ? op.Prec : op.Prec + 1);
                left = new Binary(opAt, op.Canon, left, right);
            }
            depth--;
            return left;
        }

        Node UnaryNode()
        {
            Skip();
            var at = i;
            if (Eat("-") || Eat("−")) return new Unary(at, "-", UnaryNode());
            if (Eat("+")) return new Unary(at, "+", UnaryNode());
            if (Eat("not")) return new Unary(at, "not", UnaryNode());
            if (Eat("√")) return new Call(at, "sqrt", [Primary()], Root: true);
            return Primary();
        }

        Node Primary()
        {
            Skip();
            if (i >= s.Length) throw Err("The formula ends where a value was expected.", i);
            var c = s[i];
            var at = i;
            if (c == '(')
            {
                i++;
                var v = Expression(0);
                if (!Eat(")")) throw Err("A bracket is not closed.", at);
                return new Paren(at, v);
            }
            if (c is '"' or '\'' or '“' or '„') throw Err("A calculation line has no texts: write text as a note (# …).", at);
            if (char.IsDigit(c) || (c == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))
            {
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                if (i < s.Length && s[i] is 'e' or 'E' && i + 1 < s.Length && (char.IsDigit(s[i + 1]) || s[i + 1] is '-' or '+'))
                { i += 2; while (i < s.Length && char.IsDigit(s[i])) i++; }
                var text = s[at..i];
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) throw Err($"„{text}” is not a number.", at);
                var numberEnd = i;
                var (unit, unitText) = UnitAfterNumber();
                return new Num(at, n, text, unit, unitText, unit != null && i - (unitText?.Length ?? 0) == numberEnd);
            }
            if (char.IsLetter(c) || c == '_')
            {
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] is '_' or '.')) i++;
                var word = s[at..i];
                var save = i;
                Skip();
                if (i < s.Length && s[i] == '(')
                {
                    var f = word.ToLowerInvariant();
                    if (!Functions.Contains(f)) throw Err($"„{word}” is not a function ({string.Join(", ", Functions)}).", at);
                    i++;
                    var args = new List<Node>();
                    Skip();
                    if (!Eat(")"))
                    {
                        do args.Add(Expression(0)); while (Eat(";") || Eat(","));
                        if (!Eat(")")) throw Err($"{word}(…) is not closed.", at);
                    }
                    return new Call(at, f, args);
                }
                i = save;
                return new Name(at, word);
            }
            throw Err($"„{c}” cannot stand here.", at);
        }

        /// <summary>
        /// The unit written right after a number (<c>6.0 m</c>, <c>12 kN/m</c>, <c>30°</c>, <c>5 %</c>), or none. A <c>%</c> with a
        /// value after it is the remainder (<c>10 % 3</c>), as in formulas; a word after a number that is no unit fails, saying so.
        /// </summary>
        (UnitProduct?, string?) UnitAfterNumber()
        {
            var save = i;
            while (i < s.Length && s[i] is ' ' or '\t') i++;
            if (i >= s.Length || !CalcUnits.StartsUnit(s[i])) { i = save; return (null, null); }
            var start = i;
            var u = CalcUnits.TryRead(s, ref i, spaced: false);
            if (u == null)
            {
                var j = i;
                while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
                var word = s[i..j];
                if (word is "and" or "or" or "not" || word.Length == 0) { i = save; return (null, null); }
                throw Err($"„{word}” after a number is not a unit (m, cm, kN, kN/m, MPa, °, % …).", i);
            }
            if (s[start] == '%' && u.Atoms.Count == 1)
            {
                // 10 % 3 is a remainder, as in formulas: a value follows the %.
                var k = i;
                while (k < s.Length && s[k] is ' ' or '\t') k++;
                if (k < s.Length && (char.IsLetterOrDigit(s[k]) || s[k] is '(' or '.' or '_' or '√')) { i = save; return (null, null); }
            }
            return (u, s[start..i]);
        }
    }

    // ------------------------------------------------------------------ evaluation

    /// <summary>What a line's names read: values defined above, given (Python's), and the words read as units.</summary>
    sealed class Scope(IReadOnlyDictionary<string, UnitValue> values, ISet<string> failed)
    {
        public readonly HashSet<Name> AsUnits = new(ReferenceEqualityComparer.Instance);
        public UnitValue? Get(string n) => values.TryGetValue(n, out var q) ? q : null;
        public bool Failed(string n) => failed.Contains(n);
    }

    static string Kind(UnitValue q) => q.Dim.IsNone ? "a number" : $"{CalcUnits.KindOf(q.Dim)} ({q.Shown})";

    static UnitValue Eval(Node n, Scope sc)
    {
        switch (n)
        {
            case Num x:
                return x.Unit is { } u ? new UnitValue(x.Value * u.Factor, u.Dim, u) : UnitValue.Plain(x.Value);
            case Name x:
            {
                if (IsPi(x.Id)) return UnitValue.Plain(Math.PI);
                if (x.Id.Equals("true", StringComparison.OrdinalIgnoreCase)) return UnitValue.Plain(1);
                if (x.Id.Equals("false", StringComparison.OrdinalIgnoreCase)) return UnitValue.Plain(0);
                if (sc.Get(x.Id) is { } q) return q;
                if (sc.Failed(x.Id)) throw new CalcException($"„{x.Id}” has no value: its line failed.", x.At);
                if (CalcUnits.Find(x.Id) is { } def)
                {
                    sc.AsUnits.Add(x);
                    return new UnitValue(def.Factor, def.Dim, new UnitProduct([(def, 1)]));
                }
                throw new CalcException($"„{x.Id}” has no value here: define it on a line above, or in Python above the cell.", x.At);
            }
            case Paren x: return Eval(x.Inner, sc);
            case Unary x:
            {
                var v = Eval(x.X, sc);
                return x.Op switch
                {
                    "-" => v with { Si = -v.Si },
                    "not" => UnitValue.Plain(v.Si != 0 ? 0 : 1),
                    _ => v,
                };
            }
            case Binary x: return Apply(x, Eval(x.A, sc), Eval(x.B, sc));
            case Call x: return Function(x, x.Args.Select(a => Eval(a, sc)).ToList());
        }
        throw new CalcException("Nothing to compute.", n.At);
    }

    static void Same(UnitValue a, UnitValue b, string what, int at)
    {
        if (a.Dim != b.Dim)
            throw new CalcException($"{what} {Kind(a)} and {Kind(b)}: the units do not match.", at);
    }

    /// <summary>An angle times another quantity is that quantity (radians are numbers): its angle dropped.</summary>
    static (UnitValue, UnitValue) DropAngles(UnitValue a, UnitValue b)
    {
        if (a.Dim.IsAngleOnly && !b.Dim.WithoutAngle.IsNone) a = new UnitValue(a.Si, a.Dim.WithoutAngle, a.Unit.WithoutAngle);
        if (b.Dim.IsAngleOnly && !a.Dim.WithoutAngle.IsNone) b = new UnitValue(b.Si, b.Dim.WithoutAngle, b.Unit.WithoutAngle);
        return (a, b);
    }

    static UnitValue Apply(Binary x, UnitValue a, UnitValue b)
    {
        switch (x.Op)
        {
            case "and": return UnitValue.Plain(a.Si != 0 && b.Si != 0 ? 1 : 0);
            case "or": return UnitValue.Plain(a.Si != 0 || b.Si != 0 ? 1 : 0);
            case "+" or "-":
            {
                Same(a, b, x.Op == "+" ? "Adding" : "Subtracting", x.At);
                var unit = !a.Unit.IsEmpty ? a.Unit : b.Unit;
                return new UnitValue(x.Op == "+" ? a.Si + b.Si : a.Si - b.Si, a.Dim, unit);
            }
            case "*" or "/":
            {
                (a, b) = DropAngles(a, b);
                if (x.Op == "/" && b.Si == 0) throw new CalcException("The formula divides by zero.", x.At);
                return x.Op == "*"
                    ? new UnitValue(a.Si * b.Si, a.Dim * b.Dim, a.Unit.Times(b.Unit))
                    : new UnitValue(a.Si / b.Si, a.Dim / b.Dim, a.Unit.Times(b.Unit, -1));
            }
            case "%":
            {
                Same(a, b, "The remainder of", x.At);
                if (b.Si == 0) throw new CalcException("The formula divides by zero.", x.At);
                return a with { Si = a.Si - b.Si * Math.Floor(a.Si / b.Si) };
            }
            case "^":
            {
                if (!b.Dim.IsNone) throw new CalcException($"An exponent is a plain number, not {Kind(b)}.", x.At);
                if (a.Dim.IsNone) return UnitValue.Plain(Math.Pow(a.Si, b.Si));
                return new UnitValue(Math.Pow(a.Si, b.Si), a.Dim.Pow(b.Si), a.Unit.Pow(b.Si));
            }
            case "<" or "<=" or ">" or ">=" or "==" or "!=":
            {
                Same(a, b, "Comparing", x.At);
                var (p, q) = (a.Si, b.Si);
                var tol = a.Dim.IsNone ? 1e-9 : 1e-9 * Math.Max(1, Math.Max(Math.Abs(p), Math.Abs(q)));
                var r = x.Op switch
                {
                    "<" => p < q, "<=" => p <= q, ">" => p > q, ">=" => p >= q,
                    "==" => Math.Abs(p - q) < tol, _ => Math.Abs(p - q) >= tol,
                };
                return UnitValue.Plain(r ? 1 : 0);
            }
        }
        throw new CalcException($"„{x.Op}” is not an operator.", x.At);
    }

    static UnitValue Function(Call x, List<UnitValue> v)
    {
        var f = x.Fn;
        void N(int lo, int hi)
        {
            if (v.Count < lo || v.Count > hi)
                throw new CalcException($"{f}(…) takes {(lo == hi ? lo.ToString(CultureInfo.InvariantCulture) : hi == int.MaxValue ? $"{lo} or more" : $"{lo} to {hi}")} values.", x.At);
        }
        void AllSame() { for (var k = 1; k < v.Count; k++) Same(v[0], v[k], $"{f}(…) of", x.At); }
        double Plain(int k) => v[k].Dim.IsNone ? v[k].Si : throw new CalcException($"{f}(…) takes a plain number here, not {Kind(v[k])}.", x.At);
        const double D = Math.PI / 180;
        // Rounding is done in the unit a value is shown in: round(54.04 kNm; 1) is 54.0 kNm.
        UnitValue InShown(UnitValue q, Func<double, double> g) { var u = q.Shown; return q with { Si = g(q.Si / u.Factor) * u.Factor }; }
        double Radians(UnitValue q) => q.Dim == Dim.Angle ? q.Si : q.Dim.IsNone ? q.Si * D : throw new CalcException($"{f}(…) takes an angle (° or rad) or a number of degrees, not {Kind(q)}.", x.At);
        switch (f)
        {
            case "min": N(1, int.MaxValue); AllSame(); return v.MinBy(q => q.Si);
            case "max": N(1, int.MaxValue); AllSame(); return v.MaxBy(q => q.Si);
            case "abs": N(1, 1); return v[0] with { Si = Math.Abs(v[0].Si) };
            case "round":
            {
                N(1, 2);
                if (v.Count == 1) return InShown(v[0], r => Math.Round(r, MidpointRounding.AwayFromZero));
                var step = Plain(1);
                if (step > 0 && step < 1) return InShown(v[0], r => Math.Round(r / step, MidpointRounding.AwayFromZero) * step);
                return InShown(v[0], r => Math.Round(r, (int)Math.Clamp(step, 0, 12), MidpointRounding.AwayFromZero));
            }
            case "floor": N(1, 1); return InShown(v[0], Math.Floor);
            case "ceil": N(1, 1); return InShown(v[0], Math.Ceiling);
            case "sqrt":
                N(1, 1);
                if (v[0].Si < 0) throw new CalcException("sqrt(…) of a negative number.", x.At);
                return new UnitValue(Math.Sqrt(v[0].Si), v[0].Dim.Pow(0.5), v[0].Unit.Pow(0.5));
            case "sin": N(1, 1); return UnitValue.Plain(Math.Sin(Radians(v[0])));
            case "cos": N(1, 1); return UnitValue.Plain(Math.Cos(Radians(v[0])));
            case "tan": N(1, 1); return UnitValue.Plain(Math.Tan(Radians(v[0])));
            case "atan2":
            {
                N(2, 2); AllSame();
                var r = Math.Atan2(v[0].Si, v[1].Si);
                // Plain numbers give degrees as a number, as formulas do; quantities give an angle, shown in degrees.
                return v[0].Dim.IsNone ? UnitValue.Plain(r / D) : new UnitValue(r, Dim.Angle, new UnitProduct([(CalcUnits.Find("°")!, 1)]));
            }
            case "if": N(3, 3); return v[0].Si != 0 ? v[1] : v[2];
            case "clamp":
            {
                N(3, 3); AllSame();
                var (lo, hi) = (Math.Min(v[1].Si, v[2].Si), Math.Max(v[1].Si, v[2].Si));
                return v[0] with { Si = Math.Clamp(v[0].Si, lo, hi) };
            }
            case "sum": N(1, int.MaxValue); AllSame(); return v[0] with { Si = v.Sum(q => q.Si) };
            case "average": N(1, int.MaxValue); AllSame(); return v[0] with { Si = v.Average(q => q.Si) };
            case "count": return UnitValue.Plain(v.Count);
        }
        throw new CalcException($"„{f}” is not a function.", x.At);
    }

    // ------------------------------------------------------------------ showing

    /// <summary>
    /// A value as a calculation shows it: four significant digits, at least one decimal under 1000 (<c>54.0</c>, <c>0.1667</c>,
    /// <c>1250</c>; a whole plain number as it is when <paramref name="oneDecimal"/> is false: <c>3</c>), a power of ten past a
    /// million or under 0.0001 (<c>2.1·10⁸</c>); a format (<c>0.00</c>) when one is asked.
    /// </summary>
    public static string FormatNumber(double v, string? format = null, bool oneDecimal = true)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "—";
        if (format is { Length: > 0 }) return Expr.Format(v, format);
        if (v == 0) return "0";
        var a = Math.Abs(v);
        if (a >= 1e6 || a < 1e-4)
        {
            var e = (int)Math.Floor(Math.Log10(a));
            var m = v / Math.Pow(10, e);
            if (Math.Abs(Math.Round(m, 3)) >= 10) { m /= 10; e++; }
            return Trim(m.ToString("0.000", CultureInfo.InvariantCulture), false) + "·10" + CalcUnits.Superscript(e.ToString(CultureInfo.InvariantCulture));
        }
        var decimals = Math.Clamp(3 - (int)Math.Floor(Math.Log10(a)), 0, 8);
        return Trim(Math.Round(v, decimals, MidpointRounding.AwayFromZero).ToString("0." + new string('0', Math.Max(decimals, 1)), CultureInfo.InvariantCulture), a < 1000 && oneDecimal);
    }

    static string Trim(string t, bool oneDecimal)
    {
        if (!t.Contains('.')) return t;
        t = t.TrimEnd('0');
        if (t.EndsWith('.')) t = oneDecimal ? t + "0" : t[..^1];
        return t;
    }

    /// <summary>A unit's piece: after a space, but right after the number for ° and % (<c>30°</c>, as typed: <c>5 %</c> keeps its space).</summary>
    static CalcPart UnitPart(string text, bool tight) => new("unit", (tight ? "" : " ") + text);

    static List<CalcPart> ValueParts(UnitValue q, string? format = null, UnitProduct? asked = null)
    {
        var unit = asked ?? q.Shown;
        // A plain whole number (a count from Python, a ratio) is shown as it is: 3, not 3.0.
        var o = new List<CalcPart> { new("num", FormatNumber(q.Si / unit.Factor, format, oneDecimal: !unit.IsEmpty)) };
        if (!unit.IsEmpty)
        {
            var t = unit.ToString();
            o.Add(UnitPart(t, t is "°" or "%" or "‰"));
        }
        return o;
    }

    sealed class Render(Scope sc, IReadOnlyDictionary<string, List<CalcPart>> literals, IReadOnlyDictionary<string, UnitValue> values)
    {
        public List<CalcPart> Of(Node n, bool sub) { var o = new List<CalcPart>(); Write(n, sub, o, false, false); return o; }

        public bool HasNames(Node n) => n switch
        {
            Name x => !sc.AsUnits.Contains(x) && !IsPi(x.Id) && !x.Id.Equals("true", StringComparison.OrdinalIgnoreCase) && !x.Id.Equals("false", StringComparison.OrdinalIgnoreCase),
            Paren x => HasNames(x.Inner),
            Unary x => HasNames(x.X),
            Binary x => HasNames(x.A) || HasNames(x.B),
            Call x => x.Args.Any(HasNames),
            _ => false,
        };

        void Write(Node n, bool sub, List<CalcPart> o, bool wrapUnit, bool wrapNegative)
        {
            switch (n)
            {
                case Num x:
                    o.Add(new("num", x.Text));
                    if (x.Unit != null) o.Add(UnitPart(Tidy(x.UnitText ?? x.Unit.ToString()), x.Tight && x.UnitText is "°" or "%" or "‰"));
                    break;
                case Name x:
                {
                    if (sc.AsUnits.Contains(x)) { o.Add(new("unit", x.Id)); break; }
                    if (IsPi(x.Id)) { o.Add(new("name", "π")); break; }
                    if (!sub || !values.TryGetValue(x.Id, out var q)) { o.Add(new("name", x.Id)); break; }
                    var parts = literals.TryGetValue(x.Id, out var lit) ? lit : ValueParts(q);
                    var wrap = (wrapUnit && parts.Any(p => p.T == "unit")) || (wrapNegative && q.Si < 0);
                    if (wrap) o.Add(new("paren", "("));
                    o.AddRange(parts);
                    if (wrap) o.Add(new("paren", ")"));
                    break;
                }
                case Paren x:
                    o.Add(new("paren", "("));
                    Write(x.Inner, sub, o, false, false);
                    o.Add(new("paren", ")"));
                    break;
                case Unary x:
                    o.Add(new("op", x.Op switch { "-" => "−", "not" => "not ", _ => x.Op }));
                    Write(x.X, sub, o, false, true);
                    break;
                case Binary { Op: "^" } x:
                {
                    Write(x.A, sub, o, true, true);
                    var e = new List<CalcPart>();
                    Write(x.B is Paren p ? p.Inner : x.B, sub, e, false, false);
                    o.Add(new("sup", PlainText(e)));
                    break;
                }
                case Binary x:
                {
                    Write(x.A, sub, o, false, false);
                    o.Add(new("op", x.Op switch
                    {
                        "*" => sub ? " · " : "·",
                        "/" => sub ? " / " : "/",
                        "-" => " − ",
                        "%" => " mod ",
                        "<=" => " ≤ ", ">=" => " ≥ ", "!=" => " ≠ ",
                        _ => " " + x.Op + " ",
                    }));
                    Write(x.B, sub, o, x.Op == "/", true);
                    break;
                }
                case Call { Fn: "sqrt", Args.Count: 1 } x:
                {
                    o.Add(new("op", "√"));
                    var arg = x.Args[0];
                    var e = new List<CalcPart>();
                    Write(arg, sub, e, false, false);
                    var simple = arg is Paren || e.Count == 1 && arg is Name or Num;
                    if (!simple) o.Add(new("paren", "("));
                    o.AddRange(e);
                    if (!simple) o.Add(new("paren", ")"));
                    break;
                }
                case Call x:
                    o.Add(new("fn", x.Fn));
                    o.Add(new("paren", "("));
                    for (var k = 0; k < x.Args.Count; k++)
                    {
                        if (k > 0) o.Add(new("op", "; "));
                        Write(x.Args[k], sub, o, false, false);
                    }
                    o.Add(new("paren", ")"));
                    break;
            }
        }
    }

    /// <summary>A unit as typed, with ASCII written as Unicode: <c>kN/m^2</c> → <c>kN/m²</c>, <c>kN*m</c> → <c>kN·m</c>.</summary>
    static string Tidy(string unit)
    {
        var t = unit.Trim().Replace('*', '·').Replace('×', '·').Replace('⋅', '·');
        var b = new StringBuilder();
        for (var k = 0; k < t.Length; k++)
        {
            if (t[k] == '^')
            {
                var j = k + 1;
                if (j < t.Length && t[j] is '-' or '−') j++;
                while (j < t.Length && char.IsAsciiDigit(t[j])) j++;
                var e = t[(k + 1)..j].Replace('−', '-');
                if (CalcUnits.HasSuperscript(e)) { b.Append(CalcUnits.Superscript(e)); k = j - 1; continue; }
            }
            else if (char.IsAsciiDigit(t[k]) && k > 0 && char.IsLetter(t[k - 1]))
            {
                var j = k;
                while (j < t.Length && char.IsAsciiDigit(t[j])) j++;
                b.Append(CalcUnits.Superscript(t[k..j]));
                k = j - 1;
                continue;
            }
            b.Append(t[k]);
        }
        return b.ToString();
    }

    /// <summary>The parts as plain text: an exponent in superscripts when it has them (<c>L²</c>), else after a caret (<c>x^(n+1)</c>).</summary>
    public static string PlainText(IEnumerable<CalcPart> parts)
    {
        var b = new StringBuilder();
        foreach (var p in parts)
        {
            if (p.T == "sup") b.Append(CalcUnits.HasSuperscript(p.S) ? CalcUnits.Superscript(p.S) : "^" + (p.S.Length > 1 ? "(" + p.S + ")" : p.S));
            else b.Append(p.S);
        }
        return b.ToString();
    }

    // ------------------------------------------------------------------ lines

    /// <summary>One line evaluated: what it is, the name it defines, its value (SI and shown), the parts to show, or its error.</summary>
    public sealed record Line(int Number, string Kind, string Source)
    {
        public string? Name { get; init; }
        public UnitValue? Value { get; init; }
        public UnitProduct? Unit { get; init; }
        public string? Format { get; init; }
        public List<CalcPart> Parts { get; init; } = [];
        public string? Comment { get; init; }
        public string? Error { get; init; }
        public int Column { get; init; }

        /// <summary>The line as text: a note's text, a formula with its values (<c>M = q·L²/8 = … = 54.0 kNm</c>), an error's line.</summary>
        public string Text => Kind is "text" or "blank" or "error" ? Source : PlainText(Parts);

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["line"] = Number, ["kind"] = Kind, ["text"] = Text };
            if (Name != null) o["name"] = Name;
            if (Value is { } q)
            {
                var u = Unit ?? q.Shown;
                o["si"] = Finite(q.Si);
                o["value"] = Finite(q.Si / u.Factor);
                o["unit"] = u.ToString();
                o["display"] = PlainText(ValueParts(q, Format, u));
            }
            if (Parts.Count > 0) o["parts"] = new JsonArray([.. Parts.Select(p => (JsonNode)p.ToJson())]);
            if (Comment != null) o["comment"] = Comment;
            if (Error != null) o["error"] = new JsonObject { ["message"] = Error, ["column"] = Column };
            return o;
        }
    }

    static JsonNode? Finite(double v) => double.IsFinite(v) ? JsonValue.Create(v) : null;

    /// <summary>What a cell's lines gave: each line, and the names it defined with their last values.</summary>
    public sealed record Result(List<Line> Lines, Dictionary<string, (UnitValue Value, UnitProduct Unit)> Values)
    {
        public int Errors => Lines.Count(l => l.Error != null);

        public JsonObject ToJson()
        {
            var values = new JsonObject();
            foreach (var (k, (q, u)) in Values)
                values[k] = new JsonObject
                {
                    ["si"] = Finite(q.Si), ["unit"] = u.ToString(), ["value"] = Finite(q.Si / u.Factor), ["display"] = PlainText(ValueParts(q, null, u)),
                };
            return new JsonObject
            {
                ["lines"] = new JsonArray([.. Lines.Select(l => (JsonNode)l.ToJson())]),
                ["values"] = values,
                ["errors"] = Errors,
            };
        }
    }

    /// <summary>Where a line's formula ends and its comment begins: the first <c>#</c>; none: -1.</summary>
    static int CommentAt(string line) => line.IndexOf('#');

    /// <summary>Where a line's <c>=</c> is (one that is not part of <c>==</c>, <c>&lt;=</c>, <c>&gt;=</c>, <c>!=</c>), or -1.</summary>
    static int AssignAt(string line)
    {
        for (var k = 0; k < line.Length; k++)
        {
            if (line[k] != '=') continue;
            var before = k > 0 ? line[k - 1] : ' ';
            var after = k + 1 < line.Length ? line[k + 1] : ' ';
            if (before is '<' or '>' or '!' or '=' || after == '=') { if (after == '=') k++; continue; }
            return k;
        }
        return -1;
    }

    /// <summary>Where the unit asked for begins: the last <c>|</c>, <c>-&gt;</c> or <c>→</c>; -1 and 0 when none.</summary>
    static (int At, int Length) AskAt(string f)
    {
        var bar = f.LastIndexOf('|');
        var arrow = f.LastIndexOf("->", StringComparison.Ordinal);
        var to = f.LastIndexOf('→');
        var best = new[] { (bar, 1), (arrow, 2), (to, 1) }.MaxBy(x => x.Item1);
        return best.Item1 >= 0 ? best : (-1, 0);
    }

    /// <summary>
    /// A cell's lines evaluated in order (<paramref name="source"/>, one per line), each reading the names above it and the
    /// <paramref name="inputs"/> (values from Python or from calculation cells above). A failing line is said with where it
    /// fails and the next lines go on; a name it would have defined fails where it is read.
    /// </summary>
    public static Result Evaluate(string source, IReadOnlyDictionary<string, UnitValue>? inputs = null)
    {
        var raw = (source ?? "").Replace("\r\n", "\n").Split('\n');
        if (raw.Length > MaxLines) throw new CommandException($"A calculation cell has at most {MaxLines} lines.");
        var values = new Dictionary<string, UnitValue>(inputs ?? new Dictionary<string, UnitValue>(), StringComparer.Ordinal);
        var literals = new Dictionary<string, List<CalcPart>>(StringComparer.Ordinal);
        var failed = new HashSet<string>(StringComparer.Ordinal);
        var defined = new Dictionary<string, (UnitValue, UnitProduct)>(StringComparer.Ordinal);
        var lines = new List<Line>();
        for (var k = 0; k < raw.Length; k++)
        {
            var src = raw[k].TrimEnd();
            var number = k + 1;
            var t = src.Trim();
            if (t.Length == 0) { lines.Add(new Line(number, "blank", "")); continue; }
            if (t[0] is '#' or '"' or '\'')
            {
                // A note: its text without the # (or the quotes).
                var text = t[0] == '#' ? t.TrimStart('#').Trim() : t.Trim(t[0]).Trim();
                lines.Add(new Line(number, "text", text));
                continue;
            }
            if (src.Length > Expr.MaxLength) { lines.Add(new Line(number, "error", src) { Error = $"A line is at most {Expr.MaxLength} characters.", Column = 1 }); continue; }
            var hash = CommentAt(src);
            var body = hash >= 0 ? src[..hash] : src;
            var comment = hash >= 0 ? src[(hash + 1)..].Trim() : null;
            string? name = null;
            try
            {
                var eq = AssignAt(body);
                var start = 0;
                if (eq >= 0)
                {
                    var lhs = body[..eq].Trim();
                    if (!IsName(lhs))
                        throw new CalcException(lhs.Length == 0 ? "A name is missing before =." : $"„{lhs}” cannot be a name: a line is name = formula (letters, digits and _).", body.Length - body.TrimStart().Length);
                    name = lhs;
                    start = eq + 1;
                }
                var formula = body[start..];
                var (askAt, askLength) = AskAt(formula);
                string? askText = askAt >= 0 ? formula[(askAt + askLength)..].Trim() : null;
                if (askAt >= 0) formula = formula[..askAt];
                if (formula.Trim().Length == 0) throw new CalcException("The formula is missing.", start);
                var scope = new Scope(values, failed);
                Node node;
                UnitValue q;
                // Where a formula fails is said in the line: its position in the formula moved by where the formula starts.
                try
                {
                    node = new Parser(formula, 0).Parse();
                    q = Eval(node, scope);
                }
                catch (CalcException e) { throw new CalcException(e.Message, e.At + start); }
                if (!double.IsFinite(q.Si)) throw new CalcException("The formula gives no finite number.", start);
                // A unit or a number format asked for after the bar: | kNm, | 0.00, | kNm 0.00.
                UnitProduct? asked = null;
                string? format = null;
                if (askText is { Length: > 0 })
                {
                    var words = askText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var last = words[^1];
                    if (last[0] is '0' or '#') { format = last; askText = string.Join(' ', words[..^1]); }
                    if (askText.Length > 0)
                    {
                        asked = CalcUnits.Parse(askText) ?? throw new CalcException($"„{askText}” is not a unit.", start + askAt);
                        var qd = q.Dim.IsAngleOnly || asked.Dim.IsAngleOnly ? q.Dim : q.Dim.WithoutAngle;
                        if (asked.Dim != qd && !(q.Dim.IsNone && asked.Dim.IsNone))
                            throw new CalcException($"{(name ?? "The value")} is {Kind(q)}, not {CalcUnits.KindOf(asked.Dim)} ({asked}).", start + askAt);
                        q = new UnitValue(q.Si, asked.Dim, asked);
                    }
                }
                var r = new Render(scope, literals, values);
                var parts = new List<CalcPart>();
                if (name != null) { parts.Add(new("name", name)); parts.Add(new("op", " = ")); }
                var symbolic = r.Of(node, false);
                parts.AddRange(symbolic);
                var lone = node is Num || node is Unary { Op: "-", X: Num };
                if (r.HasNames(node) && node is not Name)
                {
                    parts.Add(new("op", " = "));
                    parts.AddRange(r.Of(node, true));
                }
                var result = ValueParts(q, format, asked);
                if (!lone || asked != null || format != null) { parts.Add(new("op", " = ")); parts.AddRange(result); }
                if (name != null)
                {
                    values[name] = q;
                    failed.Remove(name);
                    defined[name] = (q, asked ?? q.Shown);
                    if (lone && asked == null && format == null) literals[name] = symbolic; else literals.Remove(name);
                }
                lines.Add(new Line(number, name != null ? "assign" : "expr", src) { Name = name, Value = q, Unit = asked, Format = format, Parts = parts, Comment = comment });
            }
            catch (CalcException e)
            {
                if (name != null) { values.Remove(name); literals.Remove(name); failed.Add(name); defined.Remove(name); }
                lines.Add(new Line(number, "error", src) { Name = name, Error = e.Message, Column = Math.Clamp(e.At, 0, src.Length) + 1, Comment = comment });
            }
        }
        return new Result(lines, defined);
    }

    /// <summary>
    /// The values a cell is given (<c>calc.evaluate</c>'s <c>inputs</c>): a name and a plain number (Python's, read as a plain
    /// number in SI), or <c>{si, unit}</c> (a value in SI with the unit it is shown in, as calculation cells pass theirs on),
    /// or <c>{value, unit}</c> (a value in that unit). Names that are not a calculation's names, and values that are not finite, are left out.
    /// </summary>
    public static Dictionary<string, UnitValue> Inputs(JsonObject? a)
    {
        var o = new Dictionary<string, UnitValue>(StringComparer.Ordinal);
        if (a == null) return o;
        foreach (var (k, v) in a)
        {
            if (!IsName(k) || o.Count >= 2000) continue;
            if (v is JsonValue jv && jv.TryGetValue<double>(out var d) && double.IsFinite(d)) { o[k] = UnitValue.Plain(d); continue; }
            if (v is not JsonObject x) continue;
            var unit = CalcUnits.Parse((string?)x["unit"]);
            double? si = x["si"] is JsonValue s && s.TryGetValue<double>(out var sv) ? sv
                : x["value"] is JsonValue vv && vv.TryGetValue<double>(out var val) ? val * (unit?.Factor ?? 1) : null;
            if (si is not { } q || !double.IsFinite(q)) continue;
            o[k] = unit != null ? new UnitValue(q, unit.Dim, unit) : UnitValue.Plain(q);
        }
        return o;
    }

    /// <summary>A cell's defined values as inputs for the cells after it (<c>{si, unit}</c>).</summary>
    public static Dictionary<string, UnitValue> AsInputs(Result r) => r.Values.ToDictionary(x => x.Key, x => new UnitValue(x.Value.Value.Si, x.Value.Value.Dim, x.Value.Unit), StringComparer.Ordinal);

    /// <summary>
    /// A formula of the calculation language evaluated alone, with units (<c>Expr.EvalQuantity</c>): its value in SI, its
    /// dimension and the unit it is shown in. <paramref name="name"/> gives a name's value (null: unknown).
    /// </summary>
    public static UnitValue EvalQuantity(string formula, Func<string, UnitValue?>? name = null)
    {
        if (formula.Length > Expr.MaxLength) throw new ExprException($"A formula is at most {Expr.MaxLength} characters.");
        try
        {
            var node = new Parser(formula, 0).Parse();
            var values = new LookupValues(name);
            return Eval(node, new Scope(values, new HashSet<string>()));
        }
        catch (CalcException e) { throw new ExprException(e.Message); }
    }

    /// <summary>A name reader as a dictionary the scope reads.</summary>
    sealed class LookupValues(Func<string, UnitValue?>? name) : IReadOnlyDictionary<string, UnitValue>
    {
        public UnitValue this[string key] => name?.Invoke(key) ?? throw new KeyNotFoundException(key);
        public IEnumerable<string> Keys => [];
        public IEnumerable<UnitValue> Values => [];
        public int Count => 0;
        public bool ContainsKey(string key) => name?.Invoke(key) != null;
        public bool TryGetValue(string key, out UnitValue value)
        {
            if (name?.Invoke(key) is { } q) { value = q; return true; }
            value = default;
            return false;
        }
        public IEnumerator<KeyValuePair<string, UnitValue>> GetEnumerator() => Enumerable.Empty<KeyValuePair<string, UnitValue>>().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    public static void Register(IModuleRegistry r)
    {
        // {source: "L = 6.0 m\nq = 12 kN/m\nM = q·L²/8", inputs?: {name: number | {si, unit} | {value, unit}}}: a calculation cell's
        // lines evaluated (docs/plan-python-notebook-2.md §5.1, decision 3506): {lines: [{line, kind, name?, si?, value?, unit?,
        // display?, parts?: [{t, s}], text, comment?, error?: {message, column}}], values: {name: {si, unit, value, display}}, errors}.
        r.Query("calc.evaluate", (_, a) =>
        {
            var source = (string?)a["source"] ?? (a["lines"] is JsonArray ls ? string.Join('\n', ls.Select(l => (string?)l ?? "")) : "");
            return Evaluate(source, Inputs(a["inputs"] as JsonObject)).ToJson();
        });
    }
}
