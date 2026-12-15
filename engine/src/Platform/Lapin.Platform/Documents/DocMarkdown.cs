using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lapin.Platform.Documents;

/// <summary>
/// Markdown as a document's blocks (docs/plan-python-notebook-2.md §1.6 and stage 6): what a notebook's Markdown cells and a
/// result's <c>lapin.out.md</c> say, written in the blocks a document keeps (docs/plan-documents.md, Blocurile) and its little
/// formatting. One rule for both: the result block of decision 3505 fills a result's Markdown through it, and Make a document
/// (decision 3508) turns a notebook's text cells into the document's own headings, paragraphs and lists with it.
/// <list type="bullet">
/// <item><c>#</c> to <c>######</c>: a heading of level 1–3 (deeper ones are 3);</item>
/// <item><c>- </c>, <c>* </c>, <c>+ </c>: a bulleted list; <c>1. </c> or <c>1) </c>: a numbered one (one level);</item>
/// <item>lines one after the other: one paragraph; a blank line ends it; <c>&gt; </c> a note (smaller, grey);</item>
/// <item>a fenced block (<c>```</c>) and a table's rows: a note paragraph per line, the cells joined by „ · ” (a document has no
/// code block and its tables come from the project);</item>
/// <item>inline: <c>**bold**</c> and <c>__bold__</c> bold, <c>*italic*</c> italic (an underscore stays a letter: <c>A_slab</c>),
/// <c>`code`</c> as its text, a link as its text, an image as its text; a rule (<c>---</c>) is left out.</item>
/// </list>
/// </summary>
public static class DocMarkdown
{
    static readonly Regex Heading = new(@"^(#{1,6})\s+(.*?)\s*#*\s*$", RegexOptions.CultureInvariant);
    static readonly Regex Bullet = new(@"^[-*+]\s+(.*)$", RegexOptions.CultureInvariant);
    static readonly Regex Ordered = new(@"^\d{1,9}[.)]\s+(.*)$", RegexOptions.CultureInvariant);
    static readonly Regex Rule = new(@"^(?:[-*_]\s*){3,}$", RegexOptions.CultureInvariant);
    static readonly Regex TableSeparator = new(@"^\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?$", RegexOptions.CultureInvariant);
    static readonly Regex Image = new(@"!\[([^\]]*)\]\([^)]*\)", RegexOptions.CultureInvariant);
    static readonly Regex Link = new(@"\[([^\]]+)\]\([^)]*\)", RegexOptions.CultureInvariant);
    static readonly Regex UnderBold = new(@"(?<![A-Za-z0-9_])__(?=\S)(.+?)(?<=\S)__(?![A-Za-z0-9_])", RegexOptions.CultureInvariant);

    /// <summary>The blocks Markdown text says, as a document keeps them (<c>{kind: "heading" | "paragraph" | "list", …}</c>).</summary>
    public static JsonArray ToBlocks(string? markdown)
    {
        var o = new JsonArray();
        if (string.IsNullOrWhiteSpace(markdown)) return o;
        var para = new List<string>();
        var items = new List<string>();
        bool? ordered = null;
        string? fence = null;

        void EndParagraph()
        {
            if (para.Count > 0) o.Add((JsonNode)new JsonObject { ["kind"] = "paragraph", ["text"] = Inline(string.Join(' ', para)) });
            para.Clear();
        }
        void EndList()
        {
            if (items.Count > 0) o.Add((JsonNode)new JsonObject { ["kind"] = "list", ["ordered"] = ordered == true, ["items"] = new JsonArray([.. items.Select(i => (JsonNode)Inline(i))]) });
            items.Clear();
            ordered = null;
        }
        void Note(string text)
        {
            if (text.Trim().Length > 0) o.Add((JsonNode)new JsonObject { ["kind"] = "paragraph", ["style"] = "note", ["text"] = text.TrimEnd() });
        }

        foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
        {
            var line = raw.TrimEnd();
            var trimmed = line.Trim();
            if (fence != null)
            {
                if (trimmed.StartsWith(fence, StringComparison.Ordinal)) { fence = null; continue; }
                // A code line as it is: no markup read in it.
                Note(Plain(line));
                continue;
            }
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                EndParagraph(); EndList();
                fence = trimmed[..3];
                continue;
            }
            if (trimmed.Length == 0) { EndParagraph(); EndList(); continue; }
            if (Heading.Match(trimmed) is { Success: true } h)
            {
                EndParagraph(); EndList();
                o.Add((JsonNode)new JsonObject { ["kind"] = "heading", ["level"] = Math.Min(3, h.Groups[1].Length), ["text"] = Inline(h.Groups[2].Value) });
                continue;
            }
            if (Rule.IsMatch(trimmed)) { EndParagraph(); EndList(); continue; }
            if (trimmed.StartsWith('|'))
            {
                EndParagraph(); EndList();
                if (TableSeparator.IsMatch(trimmed)) continue;
                var cells = trimmed.Trim('|').Split('|').Select(c => Inline(c.Trim())).Where(c => c.Length > 0);
                Note(string.Join(" · ", cells));
                continue;
            }
            var bullet = Bullet.Match(trimmed);
            var number = bullet.Success ? Match.Empty : Ordered.Match(trimmed);
            if (bullet.Success || number.Success)
            {
                EndParagraph();
                var isOrdered = number.Success;
                if (ordered != null && ordered != isOrdered) EndList();
                ordered = isOrdered;
                items.Add((bullet.Success ? bullet : number).Groups[1].Value);
                continue;
            }
            if (trimmed.StartsWith('>'))
            {
                EndParagraph(); EndList();
                Note(Inline(trimmed.TrimStart('>').Trim()));
                continue;
            }
            // A line indented under a list item goes on with it.
            if (items.Count > 0 && raw.Length > 0 && char.IsWhiteSpace(raw[0])) { items[^1] += " " + trimmed; continue; }
            EndList();
            para.Add(trimmed);
        }
        EndParagraph();
        EndList();
        return o;
    }

    /// <summary>Inline Markdown in the document's markup: bold as <c>**</c>, italic as <c>*</c>, code, links and images as their text.</summary>
    public static string Inline(string text)
    {
        var t = Image.Replace(text, "$1");
        t = Link.Replace(t, "$1");
        t = UnderBold.Replace(t, "**$1**");
        // Code as its text, its asterisks kept as letters would not be: dropped, since the document has no escape for them.
        var b = new StringBuilder();
        var code = false;
        foreach (var c in t)
        {
            if (c == '`') { code = !code; continue; }
            if (code && c == '*') continue;
            b.Append(c);
        }
        return b.ToString().Trim();
    }

    /// <summary>A line as plain text: the document's markup characters (<c>*</c>) left out.</summary>
    static string Plain(string line) => line.Replace("*", "");
}
