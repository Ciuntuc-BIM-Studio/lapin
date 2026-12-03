using System.Globalization;
using System.Text;

namespace Lapin.Archicad.Gsm;

/// <summary>
/// A parameter a library part's scripts work out (stage AC4, decision 1061): its GDL statement(s), the formula in Lapin's language
/// (<c>Expr</c>, the language of parameters with a formula and of <c>{= …}</c>) when it could be translated, else why not; the script it
/// was found in (<c>master</c>, <c>parameter</c>).
/// </summary>
public sealed record GdlFormula(string Parameter, string Gdl, string? Lapin, string? Why, string Script);

/// <summary>
/// The relations between a library part's parameters, read from its master and parameter scripts (docs/plan-bim-bridge.md §8: "GDL
/// parameters and formulas") and translated into Lapin's formula language where that is safe:
/// <list type="bullet">
/// <item><c>PARAMETERS x = …</c> (the parameter script) and <c>x = …</c> (an assignment, in the master script too) of a parameter of the
/// part; local variables assigned before are put in (<c>_w = A - 2 * gs_frame_thk</c> then <c>PARAMETERS w2 = _w / 2</c>).</item>
/// <item><c>IF … THEN … ELSE … ENDIF</c> (blocks or one line): a value set on both sides is <c>if(c; a; b)</c>; on one side only, over a
/// value known before, <c>if(c; a; before)</c>; on one side only and nothing before: the user's value when the condition does not
/// hold, which no formula says (kept as a value, its GDL in a note).</item>
/// <item>Arithmetic (<c>+ - * / ^ ** MOD DIV</c>), comparisons (<c>= &lt;&gt; # &lt; &gt; &lt;= &gt;=</c>), <c>AND OR NOT EXOR</c>,
/// parentheses, numbers and texts, <c>SIN COS TAN ATN</c> (degrees, as Lapin's), <c>SQR</c> (the square), <c>SQRT ABS MIN MAX INT CEIL
/// ROUND_INT FRA SGN</c> and <c>PI</c>.</item>
/// </list>
/// Not translated, the parameter keeping its value and the GDL text going in a note: an assignment in a loop, a subroutine or after a
/// <c>GOTO</c>; one reading a GDL global (<c>WIDO_…</c>, <c>GLOB_…</c>), a request, an array, a macro's result or a function Lapin does not
/// have; one reading itself (GDL changes it in place). A library part's names are GDL's, kept as the Lapin type's parameter names, so a
/// formula reads them as written. GDL is not case sensitive: a name is written as the parameter list spells it.
/// </summary>
public static class GdlFormulas
{
    /// <summary>The formulas of <paramref name="part"/>, its parameters' value lists (<c>VALUES "name" "a", "b"</c>: texts only) by name.</summary>
    public static (List<GdlFormula> Formulas, Dictionary<string, List<string>> Values) Read(GdlPart part)
    {
        var parameters = part.Parameters.Where(p => p.Type is not ("Title" or "Separator")).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var statements = new List<Statement>();
        foreach (var kind in new[] { "master", "parameter" })
            if (part.Script(kind) is { Length: > 0 } text) statements.AddRange(Statements(text, kind));
        var run = new Run(parameters);
        run.Execute(statements);
        return (run.Results(), run.Values);
    }

    // ------------------------------------------------------------------ tokens and statements

    enum T { Number, Text, Name, Op, End }

    readonly record struct Token(T Kind, string Value, int Line);

    sealed record Statement(List<Token> Tokens, string Source, string Script);

    static readonly HashSet<string> Words = new(StringComparer.OrdinalIgnoreCase) { "AND", "OR", "NOT", "EXOR", "MOD", "DIV", "THEN", "ELSE", "GOTO", "GOSUB", "TO", "STEP" };

    /// <summary>The script's statements: a line each, carried on to the next while a bracket is open or the line ends in a comma or an operator.</summary>
    static List<Statement> Statements(string script, string kind)
    {
        var lines = script.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var all = new List<Statement>();
        var current = new List<Token>();
        var source = new StringBuilder();
        var depth = 0;
        for (var li = 0; li < lines.Length; li++)
        {
            var tokens = Lex(lines[li], li, out var code);
            foreach (var t in tokens)
            {
                if (t.Kind == T.Op && t.Value is "(" or "[") depth++;
                if (t.Kind == T.Op && t.Value is ")" or "]") depth = Math.Max(0, depth - 1);
                current.Add(t);
            }
            if (code.Trim().Length > 0) source.Append(source.Length > 0 ? " " : "").Append(code.Trim());
            var last = current.Count > 0 ? current[^1] : default;
            var carries = current.Count > 0 && (depth > 0 || (last.Kind == T.Op && last.Value is "," or "+" or "-" or "*" or "/" or "=" or "(" or "^"));
            if (carries) continue;
            if (current.Count > 0) all.Add(new Statement(current, source.ToString(), kind));
            current = [];
            source.Clear();
            depth = 0;
        }
        if (current.Count > 0) all.Add(new Statement(current, source.ToString(), kind));
        return all;
    }

    static List<Token> Lex(string line, int li, out string code)
    {
        var tokens = new List<Token>();
        var i = 0;
        var end = line.Length;
        while (i < line.Length)
        {
            var c = line[i];
            if (c == '!') { end = i; break; }
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c is '"' or '\'' or '`' or '“' or '”' or '´')
            {
                var close = c switch { '“' => '”', '´' => '´', _ => c };
                var j = line.IndexOf(close, i + 1);
                if (j < 0) j = line.Length;
                tokens.Add(new Token(T.Text, line[(i + 1)..j], li));
                i = Math.Min(line.Length, j + 1);
                continue;
            }
            if (char.IsDigit(c) || (c == '.' && i + 1 < line.Length && char.IsDigit(line[i + 1])))
            {
                var j = i;
                while (j < line.Length && (char.IsDigit(line[j]) || line[j] == '.')) j++;
                if (j < line.Length && line[j] is 'e' or 'E' && j + 1 < line.Length && (char.IsDigit(line[j + 1]) || (line[j + 1] is '+' or '-' && j + 2 < line.Length && char.IsDigit(line[j + 2]))))
                {
                    j += 2;
                    while (j < line.Length && char.IsDigit(line[j])) j++;
                }
                tokens.Add(new Token(T.Number, line[i..j], li));
                i = j;
                continue;
            }
            if (char.IsLetter(c) || c is '_' or '~')
            {
                var j = i;
                while (j < line.Length && (char.IsLetterOrDigit(line[j]) || line[j] is '_' or '~' or '$')) j++;
                tokens.Add(new Token(T.Name, line[i..j], li));
                i = j;
                continue;
            }
            var two = i + 1 < line.Length ? line.Substring(i, 2) : "";
            if (two is "<=" or ">=" or "<>" or "**")
            {
                tokens.Add(new Token(T.Op, two, li));
                i += 2;
                continue;
            }
            tokens.Add(new Token(T.Op, c.ToString(), li));
            i++;
        }
        code = line[..end];
        return tokens;
    }

    // ------------------------------------------------------------------ expressions

    /// <summary>A translated expression: Lapin's text and its precedence (8 an atom), or why not.</summary>
    readonly record struct X(string? Text, int Prec, string? Why)
    {
        public static X Atom(string t) => new(t, 8, null);
        public static X No(string why) => new(null, 0, why);
        public bool Ok => Text != null;
    }

    /// <summary>A parser of one expression over a statement's tokens, from <c>pos</c>; names read through <c>name</c>.</summary>
    sealed class Parser(List<Token> tokens, int pos, Func<string, X> name)
    {
        public int Pos = pos;

        Token Peek => Pos < tokens.Count ? tokens[Pos] : new Token(T.End, "", -1);

        bool IsOp(string op) => Peek.Kind == T.Op && Peek.Value == op || Peek.Kind == T.Name && Words.Contains(op) && Peek.Value.Equals(op, StringComparison.OrdinalIgnoreCase);

        bool Eat(string op)
        {
            if (!IsOp(op)) return false;
            Pos++;
            return true;
        }

        // GDL's precedence, lowest first: EXOR @; OR |; AND &; comparisons; + -; * / MOD %; ^ **; unary.
        public X Expression() => Exor();

        X Exor()
        {
            var a = Or();
            while (Eat("EXOR") || Eat("@"))
            {
                var b = Or();
                a = a.Ok && b.Ok ? new X($"({Wrap(a, 4)} != 0) != ({Wrap(b, 4)} != 0)", 3, null) : Bad(a, b);
            }
            return a;
        }

        X Or()
        {
            var a = And();
            while (Eat("OR") || Eat("|")) a = Bin(a, And(), "or", 1);
            return a;
        }

        X And()
        {
            var a = Compare();
            while (Eat("AND") || Eat("&")) a = Bin(a, Compare(), "and", 2);
            return a;
        }

        X Compare()
        {
            var a = Sum();
            while (true)
            {
                string? op = Eat("<=") ? "<=" : Eat(">=") ? ">=" : Eat("<>") || Eat("#") ? "!=" : Eat("=") ? "==" : Eat("<") ? "<" : Eat(">") ? ">" : null;
                if (op == null) return a;
                a = Bin(a, Sum(), op, 3, right: true);
            }
        }

        X Sum()
        {
            var a = Product();
            while (true)
            {
                if (Eat("+")) a = Bin(a, Product(), "+", 5);
                else if (Eat("-")) a = Bin(a, Product(), "-", 5, right: true);
                else return a;
            }
        }

        X Product()
        {
            var a = Power();
            while (true)
            {
                if (Eat("*")) a = Bin(a, Power(), "*", 6);
                else if (Eat("/")) a = Bin(a, Power(), "/", 6, right: true);
                else if (Eat("MOD") || Eat("%")) a = Bin(a, Power(), "%", 6, right: true);
                else if (Eat("DIV"))
                {
                    var b = Power();
                    a = a.Ok && b.Ok ? X.Atom($"floor({a.Text} / {Wrap(b, 7)})") : Bad(a, b);
                }
                else return a;
            }
        }

        X Power()
        {
            var a = Unary();
            if (Eat("^") || Eat("**"))
            {
                var b = Power();
                return a.Ok && b.Ok ? new X($"{Wrap(a, 8)} ^ {Wrap(b, 7)}", 7, null) : Bad(a, b);
            }
            return a;
        }

        X Unary()
        {
            if (Eat("-")) { var a = Unary(); return a.Ok ? new X($"-{Wrap(a, 8)}", 7, null) : a; }
            if (Eat("+")) return Unary();
            if (Eat("NOT"))
            {
                var a = Unary();
                return a.Ok ? X.Atom($"(not {Wrap(a, 8)})") : a;
            }
            return Atom();
        }

        X Atom()
        {
            var t = Peek;
            switch (t.Kind)
            {
                case T.Number:
                    Pos++;
                    return double.TryParse(t.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? X.Atom(Num(n)) : X.No($"a number Lapin does not read ({t.Value})");
                case T.Text:
                    Pos++;
                    return X.Atom("\"" + t.Value.Replace("\"", "\"\"") + "\"");
                case T.Op when t.Value == "(":
                {
                    Pos++;
                    var a = Expression();
                    if (!Eat(")")) return X.No("a bracket not closed");
                    return a.Ok ? X.Atom($"({a.Text})") : a;
                }
                case T.Name:
                {
                    Pos++;
                    if (IsOp("("))
                    {
                        Pos++;
                        var args = new List<X>();
                        if (!IsOp(")"))
                            do args.Add(Expression()); while (Eat(","));
                        if (!Eat(")")) return X.No("a bracket not closed");
                        return Call(t.Value, args);
                    }
                    if (IsOp("["))
                    {
                        // An array's item: skipped to its closing bracket, not translated.
                        var depth = 0;
                        while (Pos < tokens.Count)
                        {
                            if (Peek.Kind == T.Op && Peek.Value == "[") depth++;
                            if (Peek.Kind == T.Op && Peek.Value == "]" && --depth == 0) { Pos++; break; }
                            Pos++;
                        }
                        return X.No($"it reads an array ({t.Value}[…])");
                    }
                    if (t.Value.Equals("PI", StringComparison.OrdinalIgnoreCase)) return X.Atom("pi");
                    return name(t.Value);
                }
                default:
                    Pos++;
                    return X.No($"a part of the expression Lapin does not read („{t.Value}”)");
            }
        }

        static X Call(string f, List<X> args)
        {
            var upper = f.ToUpperInvariant();
            if (upper is "REQUEST" or "APPLICATION_QUERY" or "LIBRARYGLOBAL") return X.No($"it asks Archicad ({upper})");
            if (upper is not ("SIN" or "COS" or "TAN" or "SQRT" or "ABS" or "CEIL" or "ATN" or "SQR" or "INT" or "ROUND_INT" or "FRA" or "SGN" or "MIN" or "MAX" or "NOT"))
                return X.No($"it calls {upper}, which Lapin's formulas do not have");
            if (args.FirstOrDefault(a => !a.Ok) is { Why: { } why }) return X.No(why);
            string A(int i) => args[i].Text!;
            string? text = f.ToUpperInvariant() switch
            {
                "SIN" or "COS" or "TAN" or "SQRT" or "ABS" or "CEIL" when args.Count == 1 => $"{f.ToLowerInvariant()}({A(0)})",
                "ATN" when args.Count == 1 => $"atan2({A(0)}; 1)",
                "SQR" when args.Count == 1 => $"{Wrap(args[0], 8)} ^ 2",
                "INT" when args.Count == 1 => $"floor({A(0)})",
                "ROUND_INT" when args.Count == 1 => $"round({A(0)})",
                "FRA" when args.Count == 1 => $"({A(0)} - floor({A(0)}))",
                "SGN" when args.Count == 1 => $"if({A(0)} > 0; 1; if({A(0)} < 0; -1; 0))",
                "MIN" or "MAX" when args.Count >= 1 => $"{f.ToLowerInvariant()}({string.Join("; ", args.Select(a => a.Text))})",
                "NOT" when args.Count == 1 => $"(not {Wrap(args[0], 8)})",
                _ => null,
            };
            if (text == null) return X.No(f.ToUpperInvariant() is "REQUEST" or "APPLICATION_QUERY" or "LIBRARYGLOBAL" ? $"it asks Archicad ({f.ToUpperInvariant()})" : $"it calls {f.ToUpperInvariant()}, which Lapin's formulas do not have");
            // A function's result reads as an atom ("^ 2" needs its brackets when it is an operand).
            return text.EndsWith(" ^ 2", StringComparison.Ordinal) ? new X(text, 7, null) : X.Atom(text);
        }

        static X Bad(X a, X b) => X.No(a.Why ?? b.Why ?? "?");

        static X Bin(X a, X b, string op, int prec, bool right = false)
        {
            if (!a.Ok || !b.Ok) return Bad(a, b);
            return new X($"{Wrap(a, prec)} {op} {Wrap(b, right ? prec + 1 : prec)}", prec, null);
        }
    }

    static string Wrap(X x, int need) => x.Prec < need ? $"({x.Text})" : x.Text!;

    static string Num(double v) => v.ToString("0.###############", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ the run

    /// <summary>What a name holds at a point of the run: its formula in Lapin's language, or why it cannot be said.</summary>
    readonly record struct Held(string? Text, string? Why, string Source, int Prec = 8);

    sealed class Run(Dictionary<string, GdlParameter> parameters)
    {
        /// <summary>The names assigned so far and what they hold (locals and parameters), by name without case.</summary>
        Dictionary<string, Held> _env = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, (string Script, List<string> Sources)> _assigned = new(StringComparer.OrdinalIgnoreCase);
        readonly List<string> _conditions = [];
        public readonly Dictionary<string, List<string>> Values = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Why the code from here on is not run straight through (in a loop, a subroutine, after a GOTO); null while it is.</summary>
        string? _crooked;

        bool IsParameter(string n) => parameters.ContainsKey(n);

        string Spelling(string n) => parameters.TryGetValue(n, out var p) ? p.Name : n;

        X Name(string n)
        {
            if (_env.TryGetValue(n, out var held))
            {
                if (held.Text == null)
                    return X.No(IsParameter(n) ? $"it reads {Spelling(n)}, which Lapin cannot work out ({held.Why})" : Local(n, held.Why));
                // The user's own value of a parameter, or one set once in the scripts (its formula is that), reads by its name;
                // anything else set before is put in, as GDL reads what was set last.
                if (IsParameter(n) && (held.Text == $"\u0001{n}" || _count.GetValueOrDefault(n) == 1)) return X.Atom(Spelling(n));
                return new X(held.Text, held.Prec, null);
            }
            if (IsParameter(n)) return X.Atom(Spelling(n));
            return X.No($"it reads {n}, which is not one of the part's parameters (a GDL global or a variable set elsewhere)");
        }

        /// <summary>Why a local cannot be put in, said of what reads it.</summary>
        static string Local(string n, string? why) => why switch
        {
            null => $"it reads {n}, which is not known there",
            _ when why.StartsWith("it reads", StringComparison.Ordinal) => why,
            _ when why.StartsWith("it is ", StringComparison.Ordinal) => $"it reads {n}, which is {why[6..]}",
            _ => $"it reads {n}, {why}",
        };


        /// <summary>How many statements set each name (a parameter set by one only reads by its name).</summary>
        readonly Dictionary<string, int> _count = new(StringComparer.OrdinalIgnoreCase);

        public void Execute(List<Statement> statements)
        {
            foreach (var st in statements)
            {
                var tk = st.Tokens;
                for (var k = 0; k + 1 < tk.Count; k++)
                    if (tk[k].Kind == T.Name && tk[k + 1].Kind == T.Op && tk[k + 1].Value == "=" && (k == 0 || Word(tk[k - 1]) is "PARAMETERS" or "THEN" or "ELSE" or ","))
                        _count[tk[k].Value] = _count.GetValueOrDefault(tk[k].Value) + 1;
            }
            var i = 0;
            Block(statements, ref i, null);
        }

        /// <summary>Statements until one of <paramref name="until"/> (ELSE, ENDIF…), which is left for the caller.</summary>
        void Block(List<Statement> s, ref int i, string[]? until)
        {
            while (i < s.Count)
            {
                var st = s[i];
                var first = st.Tokens[0];
                var word = first.Kind == T.Name ? first.Value.ToUpperInvariant() : first.Value;
                if (until != null && until.Contains(word)) return;
                i++;
                One(st, word, s, ref i);
            }
        }

        void One(Statement st, string word, List<Statement> s, ref int i)
        {
            var tk = st.Tokens;
            // A label ("10:", "sub":) starts a subroutine: what follows is not the straight run.
            if (tk.Count >= 2 && tk[0].Kind is T.Number or T.Text && tk[1].Kind == T.Op && tk[1].Value == ":") { _crooked ??= "in a subroutine"; return; }
            switch (word)
            {
                case "IF": If(st, s, ref i); return;
                case "FOR" or "WHILE" or "DO" or "REPEAT":
                {
                    var was = _crooked;
                    _crooked ??= "in a loop";
                    var close = word switch { "FOR" => "NEXT", "WHILE" => "ENDWHILE", "DO" => "WHILE", _ => "UNTIL" };
                    Block(s, ref i, [close]);
                    if (i < s.Count) i++;
                    _crooked = was;
                    return;
                }
                case "END" or "EXIT" or "RETURN" or "GOTO" or "GOSUB":
                    // After an END the rest is subroutines; after a GOTO, a jump; a GOSUB's subroutine may set what follows reads.
                    if (word is "END" or "EXIT" or "RETURN") _crooked ??= _conditions.Count == 0 ? "in a subroutine" : "after a conditional END";
                    else if (word == "GOTO") _crooked ??= "after a GOTO";
                    else if (word == "GOSUB") Taint("which a subroutine (GOSUB) may change");
                    return;
                case "PARAMETERS":
                {
                    var at = 1;
                    while (at < tk.Count)
                    {
                        if (tk[at].Kind != T.Name) return;
                        var name = tk[at].Value;
                        if (at + 1 >= tk.Count || tk[at + 1].Value != "=") return;
                        var p = new Parser(tk, at + 2, Name);
                        var x = p.Expression();
                        Assign(name, x, st);
                        at = p.Pos;
                        if (at < tk.Count && tk[at].Value == ",") at++;
                        else break;
                    }
                    return;
                }
                case "VALUES":
                    Value(tk);
                    return;
                case "CALL":
                    // A macro's returned parameters (RETURNED_PARAMETERS) are not known here.
                    if (tk.Any(t => t.Kind == T.Name && t.Value.Equals("RETURNED_PARAMETERS", StringComparison.OrdinalIgnoreCase)))
                        Taint("which a macro's returned parameters may change");
                    return;
            }
            // An assignment: name = expression (name[…] = …: an array's item, not followed).
            if (tk.Count >= 3 && tk[0].Kind == T.Name && tk[1].Kind == T.Op && tk[1].Value == "=")
            {
                var p = new Parser(tk, 2, Name);
                Assign(tk[0].Value, p.Expression(), st);
                return;
            }
            if (tk.Count >= 2 && tk[0].Kind == T.Name && tk[1].Value == "[")
            {
                _env[tk[0].Value] = new Held(null, "which is an array changed item by item", st.Source);
                if (IsParameter(tk[0].Value)) Mark(tk[0].Value, st);
            }
        }

        /// <summary>A GOSUB or a macro's returned values: what was known of the variables may no longer hold.</summary>
        void Taint(string why)
        {
            foreach (var k in _env.Keys.ToList()) if (!IsParameter(k)) _env[k] = new Held(null, why, _env[k].Source);
        }

        void Value(List<Token> tk)
        {
            // VALUES "name" "a", "b", … (a text list) or VALUES{2} …: only plain text lists are kept.
            var at = 1;
            if (at < tk.Count && tk[at].Value == "{") return;
            if (at >= tk.Count || tk[at].Kind != T.Text) return;
            var name = tk[at].Value;
            var list = new List<string>();
            for (at++; at < tk.Count; at++)
            {
                if (tk[at].Kind == T.Text) list.Add(tk[at].Value);
                else if (tk[at].Value == ",") continue;
                else return;
            }
            if (list.Count > 0 && IsParameter(name) && parameters[name].Type == "String") Values[Spelling(name)] = list;
        }

        void If(Statement st, List<Statement> s, ref int i)
        {
            var tk = st.Tokens;
            var p = new Parser(tk, 1, Name);
            var cond = p.Expression();
            var at = p.Pos;
            var hasThen = at < tk.Count && tk[at].Kind == T.Name && tk[at].Value.Equals("THEN", StringComparison.OrdinalIgnoreCase);
            if (hasThen) at++;
            var condText = cond.Ok ? cond.Text : null;
            var condWhy = cond.Why;
            if (at >= tk.Count && hasThen)
            {
                // A block: IF c THEN … [ELSE …] ENDIF.
                var before = Snapshot();
                Enter(condText, condWhy);
                Block(s, ref i, ["ELSE", "ENDIF"]);
                Leave();
                var thenEnv = Snapshot();
                Restore(before);
                Dictionary<string, Held>? elseEnv = null;
                if (i < s.Count && Word(s[i]) == "ELSE")
                {
                    var elseTokens = s[i].Tokens;
                    i++;
                    Enter(condText == null ? null : $"not ({condText})", condWhy);
                    // ELSE IF … on one line: the rest is a statement of its own.
                    if (elseTokens.Count > 1) One(new Statement(elseTokens.Skip(1).ToList(), s[i - 1].Source, s[i - 1].Script), Word(elseTokens[1]), s, ref i);
                    else Block(s, ref i, ["ENDIF"]);
                    Leave();
                    elseEnv = Snapshot();
                    Restore(before);
                }
                if (i < s.Count && Word(s[i]) == "ENDIF") i++;
                Merge(before, thenEnv, elseEnv, condText, condWhy);
                return;
            }
            // One line: IF c THEN statement [ELSE statement]; IF c GOTO label.
            var rest = tk.Skip(at).ToList();
            if (rest.Count == 0) return;
            if (!hasThen || Word(rest[0]) is "GOTO" or "GOSUB" || rest[0].Kind == T.Number || rest[0].Kind == T.Text)
            {
                _crooked ??= "after a GOTO";
                return;
            }
            var elseAt = rest.FindIndex(t => t.Kind == T.Name && t.Value.Equals("ELSE", StringComparison.OrdinalIgnoreCase));
            var thenPart = elseAt >= 0 ? rest.Take(elseAt).ToList() : rest;
            var elsePart = elseAt >= 0 ? rest.Skip(elseAt + 1).ToList() : null;
            var b = Snapshot();
            Enter(condText, condWhy);
            if (thenPart.Count > 0) One(new Statement(thenPart, st.Source, st.Script), Word(thenPart[0]), s, ref i);
            Leave();
            var te = Snapshot();
            Restore(b);
            Dictionary<string, Held>? ee = null;
            if (elsePart is { Count: > 0 })
            {
                Enter(condText == null ? null : $"not ({condText})", condWhy);
                One(new Statement(elsePart, st.Source, st.Script), Word(elsePart[0]), s, ref i);
                Leave();
                ee = Snapshot();
                Restore(b);
            }
            Merge(b, te, ee, condText, condWhy);
        }

        static string Word(Statement st) => Word(st.Tokens[0]);
        static string Word(Token t) => t.Kind == T.Name ? t.Value.ToUpperInvariant() : t.Value;

        Dictionary<string, Held> Snapshot() => new(_env, StringComparer.OrdinalIgnoreCase);
        void Restore(Dictionary<string, Held> e) => _env = new(e, StringComparer.OrdinalIgnoreCase);

        void Enter(string? cond, string? why) => _conditions.Add(cond ?? "\u0000" + (why ?? "?"));
        void Leave() => _conditions.RemoveAt(_conditions.Count - 1);

        /// <summary>After an IF: each name set on either side holds if(c; then; else), the side not setting it keeping what it held before.</summary>
        void Merge(Dictionary<string, Held> before, Dictionary<string, Held> then, Dictionary<string, Held>? otherwise, string? cond, string? condWhy)
        {
            var names = then.Keys.Concat(otherwise?.Keys ?? Enumerable.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var n in names)
            {
                var hasThen = then.TryGetValue(n, out var t);
                Held e = default;
                var hasElse = otherwise != null && otherwise.TryGetValue(n, out e);
                var hadBefore = before.TryGetValue(n, out var b);
                var changedThen = hasThen && (!hadBefore || !Equals(t, b));
                var changedElse = hasElse && (!hadBefore || !Equals(e, b));
                if (!changedThen && !changedElse) continue;
                var source = changedThen ? t.Source : e.Source;
                Held Side(bool changed, Held side) =>
                    changed ? side
                    : hadBefore ? b
                    : IsParameter(n) ? new Held($"\u0001{n}", null, source) // the parameter's own value: the user's
                    : new Held(null, "which is set only when a condition holds", source);
                var a = Side(changedThen, t);
                var c = Side(changedElse && hasElse, hasElse ? e : default);
                if (cond == null) { _env[n] = new Held(null, condWhy ?? "a condition Lapin does not read", source); continue; }
                if (a.Text == null || c.Text == null) { _env[n] = new Held(null, a.Why ?? c.Why, source); continue; }
                if (a.Text.Contains('\u0001') || c.Text.Contains('\u0001'))
                {
                    // One side keeps the user's own value of the parameter: no formula says that (it would read itself).
                    _env[n] = new Held(null, $"set only when {Shown(cond)}: otherwise the user's value, which a formula cannot keep", source);
                    continue;
                }
                _env[n] = new Held($"if({cond}; {a.Text}; {c.Text})", null, source);
            }
        }

        static string Shown(string cond) => cond.Length > 60 ? cond[..57] + "…" : cond;

        void Mark(string name, Statement st)
        {
            if (!_assigned.TryGetValue(name, out var a)) _assigned[name] = a = (st.Script, []);
            if (!a.Sources.Contains(st.Source)) a.Sources.Add(st.Source);
            _assigned[name] = (st.Script, a.Sources);
        }

        void Assign(string name, X x, Statement st)
        {
            if (IsParameter(name)) Mark(name, st);
            Held held;
            if (_crooked != null) held = new Held(null, $"it is set {_crooked}", st.Source);
            else if (!x.Ok) held = new Held(null, x.Why, st.Source);
            else held = new Held(x.Text, null, st.Source, x.Prec);
            // A parameter set unconditionally from what does not change it later reads by its own name in what follows.
            _env[name] = held;
        }

        public List<GdlFormula> Results()
        {
            var o = new List<GdlFormula>();
            foreach (var (name, (script, sources)) in _assigned)
            {
                var p = parameters[name];
                var gdl = string.Join("\n", sources);
                if (!_env.TryGetValue(name, out var held) || held.Text == null)
                {
                    o.Add(new GdlFormula(p.Name, gdl, null, held.Why ?? "it is not set on every run", script));
                    continue;
                }
                var text = held.Text;
                if (text.Contains('\u0001')) { o.Add(new GdlFormula(p.Name, gdl, null, "it keeps the user's value on some runs", script)); continue; }
                if (References(text, p.Name)) { o.Add(new GdlFormula(p.Name, gdl, null, "it reads itself (GDL changes it in place)", script)); continue; }
                if (p.IsArray) { o.Add(new GdlFormula(p.Name, gdl, null, "it is an array", script)); continue; }
                if (p.Type == "String" && !(text.StartsWith('"') || text.StartsWith("if(", StringComparison.Ordinal)))
                {
                    o.Add(new GdlFormula(p.Name, gdl, null, "a text worked out by GDL's text operations", script));
                    continue;
                }
                o.Add(new GdlFormula(p.Name, gdl, text, null, script));
            }
            return o;
        }

        static bool References(string text, string name)
        {
            var i = 0;
            while ((i = text.IndexOf(name, i, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                var before = i == 0 || !(char.IsLetterOrDigit(text[i - 1]) || text[i - 1] is '_' or '.' or '"');
                var j = i + name.Length;
                var after = j >= text.Length || !(char.IsLetterOrDigit(text[j]) || text[j] is '_' or '.' or '"');
                if (before && after) return true;
                i = j;
            }
            return false;
        }
    }
}
