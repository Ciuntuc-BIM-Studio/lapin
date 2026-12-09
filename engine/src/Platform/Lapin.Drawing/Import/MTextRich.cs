using System.Globalization;
using System.Text;
using Lapin.Drawing.Views;

namespace Lapin.Drawing.Import;

/// <summary>
/// MTEXT's inline formatting read into paragraphs of runs (forum topic 409, docs/plan-rich-text.md): <c>\L \O \K</c> lines,
/// <c>\f…|b1|i1;</c> bold and italic, <c>\H…;</c> and <c>\H…x;</c> heights (shares of the text's), <c>\C…;</c> and <c>\c…;</c>
/// colours, <c>\S…^…;</c> super- and subscripts, <c>\P</c> paragraphs, <c>\pq…;</c> alignment and <c>\px…l…;</c> indents, a list
/// item's marker and tab (<c>•^I</c>, <c>1.^I</c>) its list; braces keep what is set inside them. What Lapin writes reads back so.
/// </summary>
public static class MTextRich
{
    sealed class State
    {
        public bool B, I, U, O, K;
        public string? Color;
        public double Height = 1;
        public State Copy() => (State)MemberwiseClone();
    }

    /// <summary>The paragraphs of an MTEXT's body (its 3 and 1 groups joined); <paramref name="baseHeight"/> turns absolute heights into shares.</summary>
    public static List<MTextPara> Parse(string body, double baseHeight)
    {
        var paras = new List<MTextPara>();
        var runs = new List<MTextRun>();
        var text = new StringBuilder();
        var st = new State();
        var stack = new Stack<State>();
        string align = "left";
        double indentLeft = 0;
        void Flush(bool sub = false, bool sup = false)
        {
            if (text.Length == 0) return;
            runs.Add(new MTextRun(DxfReader.Plain(text.ToString()), st.B, st.I, st.U, st.O, st.K, sub, sup, st.Color, st.Height));
            text.Clear();
        }
        void EndPara()
        {
            Flush();
            paras.Add(Listed(runs, align, indentLeft, baseHeight));
            runs = [];
            align = "left";
            indentLeft = 0;
        }
        string Arg(ref int k)
        {
            var end = body.IndexOf(';', k);
            if (end < 0) end = body.Length;
            var v = body[k..end];
            k = end;
            return v;
        }
        for (var i = 0; i < body.Length; i++)
        {
            var ch = body[i];
            if (ch == '{') { Flush(); stack.Push(st.Copy()); continue; }
            if (ch == '}') { Flush(); if (stack.Count > 0) st = stack.Pop(); continue; }
            if (ch == '^' && i + 1 < body.Length)
            {
                var nx = body[i + 1];
                if (nx == 'I') { text.Append('\t'); i++; continue; }
                if (nx == 'J') { i++; EndPara(); continue; }
                if (nx == 'M') { i++; continue; }
                text.Append('^');
                continue;
            }
            if (ch != '\\' || i + 1 >= body.Length) { text.Append(ch); continue; }
            var c = body[++i];
            switch (c)
            {
                case '\\' or '{' or '}': text.Append(c); break;
                case 'P' or 'N': EndPara(); break;
                case '~': text.Append(' '); break;
                case 'L': Flush(); st.U = true; break;
                case 'l': Flush(); st.U = false; break;
                case 'O': Flush(); st.O = true; break;
                case 'o': Flush(); st.O = false; break;
                case 'K': Flush(); st.K = true; break;
                case 'k': Flush(); st.K = false; break;
                case 'f' or 'F':
                {
                    i++;
                    var a = Arg(ref i);
                    Flush();
                    foreach (var part in a.Split('|').Skip(1))
                    {
                        if (part.StartsWith('b')) st.B = part == "b1";
                        if (part.StartsWith('i')) st.I = part == "i1";
                    }
                    break;
                }
                case 'H':
                {
                    i++;
                    var a = Arg(ref i).Trim();
                    Flush();
                    var rel = a.EndsWith('x') || a.EndsWith('X');
                    if (double.TryParse(rel ? a[..^1] : a, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0)
                        st.Height = rel ? st.Height * v : baseHeight > 0 ? v / baseHeight : 1;
                    break;
                }
                case 'C':
                {
                    i++;
                    var a = Arg(ref i);
                    Flush();
                    if (int.TryParse(a.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var aci)) st.Color = aci is 0 or 256 or 7 ? null : DxfColors.Aci(aci);
                    break;
                }
                case 'c':
                {
                    i++;
                    var a = Arg(ref i);
                    Flush();
                    // A true colour as AutoCAD writes it: blue, green, red from the high byte down (ezdxf reads it so too).
                    if (int.TryParse(a.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var bgr)) st.Color = $"#{bgr & 0xFF:x2}{(bgr >> 8) & 0xFF:x2}{(bgr >> 16) & 0xFF:x2}";
                    break;
                }
                case 'S':
                {
                    i++;
                    var a = Arg(ref i);
                    Flush();
                    var k = a.IndexOfAny(['^', '/', '#']);
                    if (k < 0) { text.Append(a); break; }
                    var (up, down) = (a[..k].Trim(), a[(k + 1)..].Trim());
                    if (a[k] == '^' && down.Length == 0) { text.Append(up); Flush(sup: true); }
                    else if (a[k] == '^' && up.Length == 0) { text.Append(down); Flush(sub: true); }
                    else text.Append(up).Append('/').Append(down);
                    break;
                }
                case 'p':
                {
                    i++;
                    var a = Arg(ref i);
                    if (a.StartsWith('x')) a = a[1..];
                    foreach (var part in a.Split(','))
                    {
                        if (part.StartsWith('q') && part.Length > 1) align = part[1] switch { 'c' => "center", 'r' => "right", _ => "left" };
                        else if (part.StartsWith('l') && double.TryParse(part[1..], NumberStyles.Float, CultureInfo.InvariantCulture, out var l)) indentLeft = l;
                    }
                    break;
                }
                case 'A' or 'T' or 'Q' or 'W': i++; Arg(ref i); break;
                case 'U' when i + 5 < body.Length && body[i + 1] == '+':
                    text.Append("\\U").Append(body.AsSpan(i + 1, 5));
                    i += 5;
                    break;
                case 'M' when i + 6 < body.Length && body[i + 1] == '+': i += 6; break;
                default: break;
            }
        }
        EndPara();
        // Empty paragraphs at the end are no part of the text.
        while (paras.Count > 1 && paras[^1].Runs.All(r => r.Text.Length == 0)) paras.RemoveAt(paras.Count - 1);
        return paras;
    }

    /// <summary>A paragraph's list from its marker and tab (•, –, -, ·, ◦ a bullet; 1. 2) a. a number), its level from its indent (two heights a step).</summary>
    static MTextPara Listed(List<MTextRun> runs, string align, double indentLeft, double baseHeight)
    {
        var plain = string.Concat(runs.Select(r => r.Text));
        string? list = null;
        var tab = plain.IndexOf('\t');
        if (tab > 0 && tab <= 5)
        {
            var marker = plain[..tab].Trim();
            if (marker is "•" or "–" or "-" or "·" or "◦" or "▪") list = "bullet";
            else if (marker.Length >= 2 && (marker[^1] is '.' or ')') && (marker[..^1].All(char.IsDigit) || marker[..^1].All(char.IsAsciiLetterLower))) list = "number";
            if (list != null)
            {
                // The marker and its tab taken off the runs it lies in.
                var left = tab + 1;
                var kept = new List<MTextRun>();
                foreach (var r in runs)
                {
                    if (left >= r.Text.Length) { left -= r.Text.Length; continue; }
                    kept.Add(r with { Text = r.Text[left..] });
                    left = 0;
                }
                runs = kept;
            }
        }
        // Indents are in heights (Lapin writes them so): two a step; a list item's text stands a step in from its marker.
        var steps = (int)Math.Round(indentLeft / 2);
        var level = Math.Clamp(list != null ? steps - 1 : steps, 0, 8);
        var cleaned = runs.Select(r => r with { Text = r.Text.Replace('\t', ' ') }).Where(r => r.Text.Length > 0).ToList();
        return new MTextPara(cleaned.Count > 0 ? cleaned : [new MTextRun("", false, false, false, false, false, false, false, null, 1)], align, list, level, null);
    }

    /// <summary>Whether the paragraphs carry any formatting (else the MTEXT reads as plain lines, as before).</summary>
    public static bool Formatted(IReadOnlyList<MTextPara> paras) =>
        paras.Any(p => p.List != null || p.Level > 0 || p.Align != "left" || p.Runs.Any(r => r.Bold || r.Italic || r.Under || r.Over || r.Strike || r.Sub || r.Sup || r.Color != null || Math.Abs(r.Height - 1) > 1e-6));
}
