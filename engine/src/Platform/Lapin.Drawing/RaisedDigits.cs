using System.Text;
using Lapin.Geometry;
using Lapin.Drawing.Views;

namespace Lapin.Drawing;

/// <summary>
/// A value's raised digits (forum topic 625): the millimetre German drawings write raised after metres with two decimals
/// (2,13⁵). A value carries them as Unicode superscript digits (⁰…⁹), so it reads the same wherever it goes as text; a drawing
/// writes each run of them as plain digits, smaller and raised, as a formatted text's superscript is drawn (the same size and
/// lift), so the screen, sheets and the PDF print the same; DXF writes them with MTEXT's superscript stack (<c>\S5^;</c>).
/// </summary>
public static class RaisedDigits
{
    /// <summary>A raised digit's size and lift (of the text's height), as a formatted text's superscript (Texts.ScriptSize, Texts.SupRaise).</summary>
    public const double Size = 0.6, Raise = 0.33;

    const string Superscripts = "⁰¹²³⁴⁵⁶⁷⁸⁹";

    /// <summary>The digit <paramref name="d"/> (0–9) raised.</summary>
    public static string Of(int d) => Superscripts[Math.Clamp(d, 0, 9)].ToString();

    /// <summary>The plain digit a raised one stands for; null when <paramref name="ch"/> is none.</summary>
    public static char? Plain(char ch) => Superscripts.IndexOf(ch) is var i and >= 0 ? (char)('0' + i) : null;

    /// <summary>Whether a text holds a raised digit.</summary>
    public static bool Has(string? s) => s != null && s.Any(ch => Plain(ch) != null);

    /// <summary>A text cut into its runs, each plain or raised, the raised ones in plain digits ("2,13⁵" → "2,13", "5" raised).</summary>
    public static List<(string Text, bool Raised)> Runs(string s)
    {
        var o = new List<(string, bool)>();
        var b = new StringBuilder();
        bool? cur = null;
        foreach (var ch in s)
        {
            var p = Plain(ch);
            var raised = p != null;
            if (cur is { } c && c != raised) { o.Add((b.ToString(), c)); b.Clear(); }
            cur = raised;
            b.Append(p ?? ch);
        }
        if (cur is { } last) o.Add((b.ToString(), last));
        return o;
    }

    /// <summary>A text's width at cap height <paramref name="h"/> with its raised digits as drawn (smaller), in h's unit.</summary>
    public static double Width(string s, double h, string? font = null, bool bold = false, bool italic = false) =>
        Runs(s).Sum(r => TextMeasure.Width(r.Text, r.Raised ? h * Size : h, font, bold, italic));

    /// <summary>A text for a DXF dimension's text: its raised digits as MTEXT's superscript stack (2,13⁵ → <c>2,13\S5^;</c>).</summary>
    public static string ForMText(string s) =>
        string.Concat(Runs(s).Select(r => r.Raised ? $"\\S{r.Text}^;" : r.Text));

    /// <summary>
    /// A text written as pieces (view coordinates; <paramref name="mm"/>: view metres a paper millimetre): its plain runs at its
    /// height, its raised ones smaller and lifted, side by side along its angle, the whole anchored and set on its baseline as the
    /// one text was. A text with no raised digit is itself.
    /// </summary>
    public static IEnumerable<PenText> Pieces(PenText t, double mm)
    {
        var runs = Runs(t.Text);
        if (!runs.Any(r => r.Raised)) { yield return t; yield break; }
        var a = t.Angle * Math.PI / 180;
        var (u, n) = (new Vec2(Math.Cos(a), Math.Sin(a)), new Vec2(-Math.Sin(a), Math.Cos(a)));
        var widths = runs.Select(r => TextMeasure.Width(r.Text, (r.Raised ? t.Height * Size : t.Height), t.Font, t.Bold, t.Italic) * mm).ToList();
        var total = widths.Sum();
        var start = t.Anchor switch { "start" => t.At, "end" => t.At - u * total, _ => t.At - u * (total / 2) };
        // A raised piece's own baseline set so its foot stands Raise of the height over the text's foot.
        var k = t.Baseline switch { "middle" => 0.5, "top" => 1.0, _ => 0.0 };
        var lift = (Raise + (Size - 1) * k) * t.Height * mm;
        var x = 0.0;
        for (var i = 0; i < runs.Count; i++)
        {
            var (text, raised) = runs[i];
            yield return t with
            {
                At = start + u * x + (raised ? n * lift : default), Text = text, Height = raised ? t.Height * Size : t.Height, Anchor = "start",
                Paragraph = null, PartOf = null,
            };
            x += widths[i];
        }
    }
}
