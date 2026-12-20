using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// The space layout's text (docs/plan-space-layout.md §1.7, decision 3587): short lines a small model writes well and a person
/// reads, kept in the notebook's <c># %% [layout]</c> cell. Line by line (<c>#</c> starts a comment):
/// <code>
/// x: A=0, B=+4.20, C=+3.60          the axes across x (vertical lines), each from 0 or after the one before (+)
/// y: 1=0, 2=+3.60, 3=+4.20          the axes across y (horizontal lines)
/// module: 0.10                       what positions in metres snap to (10 cm by default)
/// frame: 60, 0, 23.5               where the grid lies in the project: origin x, y and angle (degrees), or frame: ucs
/// ground: P1                       the layout's storey at the project's ±0.00: those under it go down to the basements
/// function soverom = Bedroom       a word of the user's language for a function (or stair, terrace…), read wherever a function or an id is
/// living  = room Living 28 "Living room"   the programme: id = kind (room, stair, outdoor) function, target net m², name
/// bed1    = room Bedroom 13 width=2.70 ratio=1.8 locked   what Adjust holds a space to (decision 3588)
/// stair   = stair
/// terrace = outdoor terrace
/// P: x@B [ y@2 [living, kitchen], y@1.50,3.00 [hall, stair, wc] ]   a storey's cut tree
/// P + terrace: C..D, 1..2           a block: the rectangle's cells given to a space (L and T shapes, outdoor spaces)
/// P - C..D, 2..3                    the rectangle's cells left empty
/// P edge living|kitchen: open       the pieces between two spaces (or a space and outside) given a role
/// P edge x=A 1..2: glazed           the pieces on a line between two positions given a role
/// need kitchen ~ living: open       a requirement, checked against the layout (<see cref="LayoutNeed"/>, stage 4)
/// brief E: 2 bedroom 13, bath, stair the brief, summarised: what a storey is asked to hold (<see cref="LayoutBrief"/>)
/// </code>
/// A cut <c>x@B,C [a, b, c]</c> cuts its part with vertical lines at x = B and x = C into three parts, west to east;
/// <c>y@…</c> with horizontal lines, south to north; <c>.</c> leaves a part empty. A position is an axis's name, metres, a
/// value from the notebook (a name), or a sum (<c>B+1.20</c>, <c>2-0.90</c>); a leading <c>+</c>/<c>-</c> measures from the
/// start/end of the part being cut. A bare number that is an axis's name on that direction is the axis (<c>y@2</c>: axis 2;
/// write <c>2.0</c> for 2 m). A storey's region is its axes' extent unless given: <c>P (A..C, 1..3): …</c>. A tree may run
/// over several lines while its brackets are open.
/// </summary>
public static class LayoutText
{
    public const long DefaultModule = 100;

    static readonly Regex AxisLine = new(@"^(x|y)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex ModuleLine = new(@"^module\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex TitleLine = new(@"^title\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex FrameLine = new(@"^frame\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex GroundLine = new(@"^ground\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex FunctionLine = new(@"^function\s+(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex FunctionAlias = new(@"^([\p{L}_][\p{L}\p{N}_-]*)\s*=\s*([\p{L}_][\p{L}\p{N}_-]*)$");
    static readonly Regex ShellLine = new(@"^shell\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex ProgrammeLine = new(@"^([\p{L}_][\p{L}\p{N}_-]*)\s*=\s*(.*)$");
    const string StoreyName = @"(""[^""]+""|[\p{L}\p{N}_.]+)";
    static readonly Regex EdgeLine = new(@"^" + StoreyName + @"\s+edge\s+(.*?)\s*:\s*([\p{L}]+)\s*$", RegexOptions.IgnoreCase);
    static readonly Regex BlockLine = new(@"^" + StoreyName + @"\s*\+\s*([\p{L}_][\p{L}\p{N}_-]*)\s*:\s*(.*)$");
    static readonly Regex ClearLine = new(@"^" + StoreyName + @"\s*-\s*:?\s*(.*)$");
    static readonly Regex TreeLine = new(@"^" + StoreyName + @"\s*(?:\(([^)]*)\))?\s*:\s*(.*)$");
    static readonly Regex Ident = new(@"^[\p{L}_][\p{L}\p{N}_-]*$");
    static readonly Regex NeedLine = new(@"^need\s+(?!=)(.+)$", RegexOptions.IgnoreCase);
    static readonly Regex AssignLine = new(@"^assign\s+" + StoreyName + @"\s+([\p{L}_][\p{L}\p{N}_-]*)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex BriefLine = new(@"^brief\s+(?!=)" + StoreyName + @"\s*:\s*(.*)$", RegexOptions.IgnoreCase);
    static readonly Regex BriefItemRx = new(@"^(?:(\d+)\s*[x×]?\s+)?([\p{L}_][\p{L}\p{N}_-]*)(?:\s*[x×]\s*(\d+))?(?:\s+(\d+(?:\.\d+)?)\s*(?:m2|m²|sqm)?)?$", RegexOptions.IgnoreCase);
    const string Id = @"[\p{L}_][\p{L}\p{N}_-]*";
    const string Number = @"(?:\d+(?:\.\d+)?|\.\d+)";
    static readonly Regex NeedPair = new(@"^(" + Id + @")\s*(!~|~|->)\s*(" + Id + @")\s*(?::\s*(\S+))?$");
    static readonly Regex NeedWord = new(@"^(" + Id + @")\s+(door|over)\s+(" + Id + @")$", RegexOptions.IgnoreCase);
    static readonly Regex NeedFacade = new(@"^(" + Id + @")\s+facade\s+(.+)$", RegexOptions.IgnoreCase);
    static readonly Regex NeedSize = new(@"^(" + Id + @")\s+(width|ratio)\s+(" + Number + @")\s*m?$", RegexOptions.IgnoreCase);
    static readonly Regex NeedArea = new(@"^(" + Id + @")\s+area\s+(" + Number + @")?\s*(\.\.)?\s*(" + Number + @")?\s*(?:m2|m²)?$", RegexOptions.IgnoreCase);

    /// <summary>A number as the text writes it: invariant, no trailing zeros (4.2, 0.1, 28).</summary>
    public static string Num(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    // ─── Reading ─────────────────────────────────────────────────────────

    /// <summary>The layout a text describes, with what is wrong in it (never throws).</summary>
    public static Layout Parse(string? text)
    {
        var diags = new List<LayoutDiagnostic>();
        string? title = null;
        LayoutFrame? frame = null;
        (string Name, int Line)? ground = null;
        var axesX = new List<LayoutAxis>();
        var axesY = new List<LayoutAxis>();
        var module = DefaultModule;
        var programme = new List<LayoutSpace>();
        var needs = new List<LayoutNeed>();
        var brief = new List<LayoutBrief>();
        string? briefRoof = null;
        string? shell = null;
        var assigns = new List<LayoutAssign>();
        var storeys = new List<(string Name, int Line, Range2? Region, CutNode? Tree, List<StoreyOp> Ops)>();
        int StoreyIndex(string name, int line)
        {
            var i = storeys.FindIndex(s => s.Name == name);
            if (i >= 0) return i;
            storeys.Add((name, line, null, null, []));
            return storeys.Count - 1;
        }
        void Err(int line, int col, string m) => diags.Add(new(line, col, m, true));

        // The layout's own words (function soverom = Bedroom) first: a word means its function on every line, before or after it.
        var words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (line, no) in Statements(text ?? "", []))
        {
            var fm = FunctionLine.Match(line);
            if (!fm.Success) continue;
            var am = FunctionAlias.Match(fm.Groups[1].Value.Trim());
            if (!am.Success) { Err(no, 1, "function gives a word its meaning: function soverom = Bedroom (one word = a function, or stair, terrace…)."); continue; }
            var (word, means) = (am.Groups[1].Value, am.Groups[2].Value);
            if (words.TryGetValue(word, out var was) && !was.Equals(means, StringComparison.OrdinalIgnoreCase)) { Err(no, 1, $"„{word}” is given two meanings: {was} and {means}."); continue; }
            if (words.ContainsKey(means) || word.Equals(means, StringComparison.OrdinalIgnoreCase)) { Err(no, 1, $"function {word} = {means}: a word means a function Lapin knows, not another word of the layout."); continue; }
            words[word] = means;
        }

        foreach (var (line, no) in Statements(text ?? "", diags))
        {
            Match m;
            if (FunctionLine.IsMatch(line)) continue;
            if ((m = TitleLine.Match(line)).Success) { title = Unquote(m.Groups[1].Value.Trim()); continue; }
            if ((m = FrameLine.Match(line)).Success)
            {
                if (frame != null) { Err(no, 1, "One frame: line per layout."); continue; }
                frame = ParseFrame(m.Groups[1].Value.Trim(), no, diags);
                continue;
            }
            if ((m = GroundLine.Match(line)).Success)
            {
                if (ground != null) { Err(no, 1, "One ground: line per layout."); continue; }
                ground = (m.Groups[1].Value.Trim(), no);
                continue;
            }
            if ((m = ShellLine.Match(line)).Success)
            {
                var name = Unquote(m.Groups[1].Value.Trim());
                if (name.Length == 0) Err(no, 1, "shell: names one of the project's shells (shell: Body).");
                else if (shell != null) Err(no, 1, "One shell: line per layout.");
                else shell = name;
                continue;
            }
            if ((m = AssignLine.Match(line)).Success)
            {
                var cells = m.Groups[3].Value.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                if (cells.Count == 0) { Err(no, 1, "assign P living: names the cells (B.1, B.2)."); continue; }
                assigns.Add(new LayoutAssign(Unquote(m.Groups[1].Value), m.Groups[2].Value, cells, no));
                continue;
            }
            if ((m = ModuleLine.Match(line)).Success)
            {
                if (double.TryParse(StripUnit(m.Groups[1].Value.Trim()), NumberStyles.Float, CultureInfo.InvariantCulture, out var mod) && mod >= 0.001 && mod <= 10)
                    module = Mm.Of(mod);
                else Err(no, 1, $"The module is a length in metres (0.10 for 10 cm), not „{m.Groups[1].Value.Trim()}”.");
                continue;
            }
            if ((m = NeedLine.Match(line)).Success)
            {
                if (ParseNeed(m.Groups[1].Value.Trim(), no, diags) is { } need) needs.Add(need);
                continue;
            }
            if ((m = BriefLine.Match(line)).Success)
            {
                var name = Unquote(m.Groups[1].Value);
                if (name.Equals("roof", StringComparison.OrdinalIgnoreCase))
                {
                    var r = m.Groups[2].Value.Trim().ToLowerInvariant();
                    if (r.Length == 0) Err(no, 1, "brief roof: takes the roof's kind (hipped, gable, shed, flat or none).");
                    else briefRoof = r;
                    continue;
                }
                if (brief.Any(b => b.Storey == name)) { Err(no, 1, $"The brief for {name} is given twice: one brief line per storey."); continue; }
                if (ParseBrief(name, m.Groups[2].Value, no, diags, words) is { } b) brief.Add(b);
                continue;
            }
            if ((m = AxisLine.Match(line)).Success)
            {
                var dir = char.ToLowerInvariant(m.Groups[1].Value[0]);
                var list = dir == 'x' ? axesX : axesY;
                foreach (var item in SplitTop(m.Groups[2].Value, ','))
                {
                    var t = item.Trim();
                    if (t.Length == 0) continue;
                    var eq = t.IndexOf('=');
                    if (eq <= 0) { Err(no, 1, $"An axis is written name=position (A=0, B=+4.20), not „{t}”."); continue; }
                    var name = t[..eq].Trim();
                    if (!Regex.IsMatch(name, @"^[\p{L}\p{N}_']+$")) { Err(no, 1, $"„{name}” is not an axis name: letters and digits only."); continue; }
                    if (list.Any(a => a.Name == name)) { Err(no, 1, $"The axis {name} on {dir} is given twice."); continue; }
                    if (ParsePos(t[(eq + 1)..], no, diags) is { } p) list.Add(new LayoutAxis(name, p, no));
                }
                continue;
            }
            if ((m = EdgeLine.Match(line)).Success)
            {
                var si = StoreyIndex(Unquote(m.Groups[1].Value), no);
                var role = m.Groups[3].Value.ToLowerInvariant();
                if (!SegmentRoles.All.Contains(role)) { Err(no, 1, $"„{m.Groups[3].Value}” is not a role: {string.Join(", ", SegmentRoles.All)}."); continue; }
                if (ParseEdge(m.Groups[2].Value.Trim(), role, no, diags) is { } op) storeys[si].Ops.Add(op);
                continue;
            }
            if ((m = BlockLine.Match(line)).Success)
            {
                var si = StoreyIndex(Unquote(m.Groups[1].Value), no);
                if (IsShape(m.Groups[3].Value)) { if (ParseShape(m.Groups[3].Value, no, diags) is { } pts) storeys[si].Ops.Add(new ShapeOp(m.Groups[2].Value, pts, no)); }
                else if (ParseRange(m.Groups[3].Value, no, diags) is { } r) storeys[si].Ops.Add(new BlockOp(m.Groups[2].Value, r, no));
                continue;
            }
            if ((m = ProgrammeLine.Match(line)).Success)
            {
                var id = m.Groups[1].Value;
                if (programme.Any(p => p.Id == id)) { Err(no, 1, $"The space „{id}” is in the programme twice."); continue; }
                if (ParseEntry(id, m.Groups[2].Value, no, diags, words) is { } entry) programme.Add(entry);
                continue;
            }
            if ((m = TreeLine.Match(line)).Success)
            {
                var name = Unquote(m.Groups[1].Value);
                if (name.Equals("x", StringComparison.OrdinalIgnoreCase) || name.Equals("y", StringComparison.OrdinalIgnoreCase)) { Err(no, 1, "A storey cannot be called x or y."); continue; }
                var si = StoreyIndex(name, no);
                var s = storeys[si];
                if (s.Tree != null) { Err(no, 1, $"The storey {name} has a cut tree already: one per storey (add blocks with {name} + space: …)."); continue; }
                Range2? region = null;
                if (m.Groups[2].Success && m.Groups[2].Value.Trim().Length > 0)
                {
                    region = ParseRange(m.Groups[2].Value, no, diags);
                    if (region == null) continue;
                }
                var tree = ParseTree(m.Groups[3].Value, no, diags);
                if (tree != null) storeys[si] = (s.Name, s.Line, region, tree, s.Ops);
                continue;
            }
            if ((m = ClearLine.Match(line)).Success)
            {
                var si = StoreyIndex(Unquote(m.Groups[1].Value), no);
                if (IsShape(m.Groups[2].Value)) { if (ParseShape(m.Groups[2].Value, no, diags) is { } pts) storeys[si].Ops.Add(new ShapeOp(null, pts, no)); }
                else if (ParseRange(m.Groups[2].Value, no, diags) is { } r) storeys[si].Ops.Add(new ClearOp(r, no));
                continue;
            }
            Err(no, 1, $"Not understood: „{Short(line)}”. A line is an axis line (x: …, y: …), module: …, a programme entry (id = room …), a requirement (need a ~ b), the brief (brief P: living, kitchen, stair), or a storey's tree, block (P + id: …), clearing (P - …) or edge (P edge a|b: role).");
        }

        // Spaces named only in a storey: taken by their id (living, bed2, terrace), and said.
        var known = programme.Select(p => p.Id).ToHashSet();
        foreach (var s in storeys)
            foreach (var (id, line) in Named(s.Tree, s.Ops))
                if (known.Add(id))
                {
                    var guess = Guess(id, line, words);
                    programme.Add(guess);
                    diags.Add(new(line, 1, $"„{id}” is not in the programme: taken as {(guess.Kind == SpaceKinds.Room ? $"a room{(guess.Function is { Length: > 0 } f ? $" ({f})" : "")}" : guess.Kind == SpaceKinds.Stair ? "the stair" : $"an outdoor space ({guess.Function})")}.", false));
                }
        if (shell == null) foreach (var a in assigns) Err(a.Line, 1, "assign lines give a shell's cells: the layout needs a shell: line first.");
        if (ground is { } gr && !storeys.Any(s => string.Equals(s.Name, gr.Name, StringComparison.OrdinalIgnoreCase)))
            Err(gr.Line, 1, $"ground: {gr.Name} is not a storey of the layout{(storeys.Count > 0 ? $" ({string.Join(", ", storeys.Select(s => s.Name).Distinct())})" : "")}.");
        if (shell != null && frame != null) Err(frame.Line, 1, $"With shell: {shell}, the layout lies where the shell does: no frame: line.");
        if (shell != null)
        {
            foreach (var s in storeys.Where(s => s.Tree != null || s.Ops.Any(o => o is BlockOp or ClearOp or ShapeOp)))
                Err(s.Line, 1, $"With shell: {shell}, the shell's knives cut the storeys: give its cells to spaces with assign {s.Name} space: cells, not a tree or blocks.");
            foreach (var a in assigns) if (known.Add(a.Space)) programme.Add(Guess(a.Space, a.Line, words));
        }
        return new Layout(title, axesX, axesY, module, programme,
            storeys.Select(s => new StoreyLayout(s.Name, s.Region, s.Tree, s.Ops, s.Line)).ToList(), diags) { Needs = needs, Brief = brief, BriefRoof = briefRoof, Shell = shell, Assigns = assigns, Frame = frame, Words = words, Ground = ground?.Name };
    }

    /// <summary>
    /// A <c>frame:</c> line's value: <c>ucs</c> (the project's user coordinate system), or the origin and the angle,
    /// <c>60, 0, 23.5</c> (x, y in metres; degrees anticlockwise from the project's x, 0 when left out).
    /// </summary>
    static LayoutFrame? ParseFrame(string v, int no, List<LayoutDiagnostic> diags)
    {
        if (v.Equals("ucs", StringComparison.OrdinalIgnoreCase)) return new LayoutFrame(true, 0, 0, 0, no);
        var parts = v.Split(',', StringSplitOptions.TrimEntries);
        var nums = new List<double>();
        foreach (var p in parts)
        {
            var t = p.TrimEnd('°').Replace("deg", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (!double.TryParse(StripUnit(t), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n)) { nums.Clear(); break; }
            nums.Add(n);
        }
        if (nums.Count is < 2 or > 3)
        {
            Fail(diags, no, 1, $"frame: is the project's UCS (frame: ucs) or the grid's origin and angle (frame: 60, 0, 23.5: x, y in metres, degrees anticlockwise), not „{v}”.");
            return null;
        }
        return new LayoutFrame(false, nums[0], nums[1], nums.Count > 2 ? nums[2] : 0, no);
    }

    /// <summary>A frame as the text writes it.</summary>
    public static string FrameText(LayoutFrame f) => f.Ucs ? "ucs" : Math.Abs(f.Angle) < 1e-12 ? $"{Num(f.X)}, {Num(f.Y)}" : $"{Num(f.X)}, {Num(f.Y)}, {Num(f.Angle)}";

    /// <summary>
    /// A storey's brief after <c>brief P:</c>: items split at commas, each <c>[count] word [area]</c> (<c>2 bedroom 13</c>,
    /// <c>bedroom x2</c>, <c>living 28</c>, <c>stair</c>); the word read as an id is (<see cref="Guess"/>), plurals too.
    /// </summary>
    public static LayoutBrief? ParseBrief(string storey, string text, int line, List<LayoutDiagnostic> diags, IReadOnlyDictionary<string, string>? words = null)
    {
        var items = new List<BriefItem>();
        foreach (var raw in SplitTop(text, ','))
        {
            var t = raw.Trim();
            if (t.Length == 0) continue;
            var m = BriefItemRx.Match(t);
            if (!m.Success) { Fail(diags, line, 1, $"Not a brief item: „{Short(t)}”. An item is [count] function [m²]: 2 bedroom 13, living 28, bath, stair."); return null; }
            var count = m.Groups[1].Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 1;
            if (count < 1) { Fail(diags, line, 1, $"„{t}”: a count is 1 or more."); return null; }
            double? area = m.Groups[4].Success ? double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : null;
            if (area is <= 0) { Fail(diags, line, 1, $"„{t}”: a target area is more than 0 m²."); return null; }
            var (kind, function) = BriefWord(m.Groups[2].Value, words);
            if (kind == SpaceKinds.Room && function == null)
            {
                function = char.ToUpperInvariant(m.Groups[2].Value[0]) + m.Groups[2].Value[1..].ToLowerInvariant();
                diags.Add(new(line, 1, $"„{m.Groups[2].Value}” is not a usual function (living, kitchen, dining, bedroom, bath, wc, hall, storage, office, technical, stair, terrace): matched to spaces of function {function}.", false));
            }
            items.Add(new BriefItem(m.Groups[2].Value.ToLowerInvariant(), kind, function, count, area));
        }
        if (items.Count == 0) { Fail(diags, line, 1, $"brief {storey}: lists what the storey holds: living, kitchen, 2 bedroom, bath, stair."); return null; }
        return new LayoutBrief(storey, items, line);
    }

    /// <summary>A brief's word as a kind and function: as an id is read, singular or plural; <c>outdoor</c> any outdoor space, <c>circulation</c> a hall.</summary>
    public static (string Kind, string? Function) BriefWord(string word, IReadOnlyDictionary<string, string>? words = null)
    {
        if (Means(word, words) is { } means) return Known(means);
        var w = word.ToLowerInvariant();
        if (w is "outdoor" or "outdoors") return (SpaceKinds.Outdoor, null);
        if (w is "circulation") return (SpaceKinds.Room, "Circulation");
        foreach (var form in new[] { w, w.EndsWith("ies") ? w[..^3] + "y" : w, w.EndsWith("es") ? w[..^2] : w, w.EndsWith('s') ? w[..^1] : w })
        {
            var g = Guess(form, 0);
            if (g.Kind != SpaceKinds.Room || g.Function != null) return (g.Kind, g.Kind == SpaceKinds.Stair ? null : g.Function);
            if (IndicativeFunctions.FirstOrDefault(f => f.Equals(form, StringComparison.OrdinalIgnoreCase)) is { } f) return (SpaceKinds.Room, f);
        }
        return (SpaceKinds.Room, null);
    }

    /// <summary>What a word of the layout's own means (<c>function soverom = Bedroom</c>), or null.</summary>
    static string? Means(string word, IReadOnlyDictionary<string, string>? words) => words != null && words.TryGetValue(word, out var m) ? m : null;

    /// <summary>A word a <c>function</c> line gives as it is written on a programme line: a kind or outdoor kind in lower case, a usual function as Lapin writes it, any other as given.</summary>
    static string Canonical(string means)
    {
        var l = means.ToLowerInvariant();
        if (SpaceKinds.All.Contains(l) || SpaceKinds.OutdoorKinds.Contains(l)) return l;
        return IndicativeFunctions.FirstOrDefault(f => f.Equals(means, StringComparison.OrdinalIgnoreCase)) ?? means;
    }

    /// <summary>The kind and function a <c>function</c> line's meaning stands for: the usual words (stair, terrace, bedroom, hall…), else a room of that function.</summary>
    static (string Kind, string? Function) Known(string means)
    {
        var l = means.ToLowerInvariant();
        if (l is "outdoor" or "outdoors") return (SpaceKinds.Outdoor, null);
        if (SpaceKinds.OutdoorKinds.Contains(l)) return (SpaceKinds.Outdoor, l);
        var g = Guess(l, 0);
        if (g.Kind != SpaceKinds.Room || g.Function != null) return (g.Kind, g.Kind == SpaceKinds.Stair ? null : g.Function);
        return (SpaceKinds.Room, Canonical(means));
    }

    static readonly string[] IndicativeFunctions = ["Living", "Kitchen", "Dining", "Bedroom", "Bath", "WC", "Circulation", "Storage", "Office", "Technical", "Garage"];

    /// <summary>A brief's item as the text writes it: <c>2 bedroom 13</c>.</summary>
    public static string BriefItemText(BriefItem i) => $"{(i.Count > 1 ? $"{i.Count} " : "")}{i.Word}{(i.Area is { } a ? $" {Num(a)}" : "")}";

    /// <summary>A storey's brief as the text writes it, after <c>brief</c>: <c>E: 2 bedroom 13, bath, stair</c>.</summary>
    public static string BriefText(LayoutBrief b) => $"{(Regex.IsMatch(b.Storey, @"^[\p{L}\p{N}_.]+$") ? b.Storey : $"\"{b.Storey}\"")}: {string.Join(", ", b.Items.Select(BriefItemText))}";

    const string NeedForms = "need a ~ b, need a ~ b: open, need a !~ b, need a door b, need a facade S, need a over b, need a width 1.20, need a area 25..30, need a ratio 1.5";

    /// <summary>A requirement's line after <c>need</c> (<see cref="LayoutNeed"/>); null, with an error, when it is not one.</summary>
    public static LayoutNeed? ParseNeed(string text, int line, List<LayoutDiagnostic> diags)
    {
        Match m;
        if ((m = NeedPair.Match(text)).Success)
        {
            var apart = m.Groups[2].Value == "!~";
            string? role = null;
            if (m.Groups[4].Success)
            {
                role = m.Groups[4].Value.ToLowerInvariant();
                if (apart) { Fail(diags, line, 1, $"need {m.Groups[1].Value} !~ {m.Groups[3].Value} takes no role: they share no side at all."); return null; }
                if (!SegmentRoles.All.Contains(role)) { Fail(diags, line, 1, $"„{m.Groups[4].Value}” is not a role: {string.Join(", ", SegmentRoles.All)}."); return null; }
            }
            return new LayoutNeed(apart ? NeedKinds.Apart : NeedKinds.Adjacent, m.Groups[1].Value, m.Groups[3].Value, line) { Role = role };
        }
        if ((m = NeedWord.Match(text)).Success)
            return new LayoutNeed(m.Groups[2].Value.ToLowerInvariant(), m.Groups[1].Value, m.Groups[3].Value, line);
        if ((m = NeedFacade.Match(text)).Success)
        {
            var points = new List<string>();
            foreach (var f in m.Groups[2].Value.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries))
            {
                var u = f.ToUpperInvariant();
                if (!NeedKinds.Compass.Any(c => c.Name == u)) { Fail(diags, line, 1, $"„{f}” is not a façade: N, NE, E, SE, S, SW, W or NW."); return null; }
                if (!points.Contains(u)) points.Add(u);
            }
            return new LayoutNeed(NeedKinds.Facade, m.Groups[1].Value, null, line) { Facades = points };
        }
        if ((m = NeedSize.Match(text)).Success)
        {
            var kind = m.Groups[2].Value.ToLowerInvariant();
            var v = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            if (!(v > 0) || (kind == NeedKinds.Ratio && v < 1)) { Fail(diags, line, 1, kind == NeedKinds.Ratio ? "A ratio is the long side over the short one: 1 or more (1.5)." : "A width is a length in metres, more than 0 (1.20)."); return null; }
            return kind == NeedKinds.Width ? new LayoutNeed(kind, m.Groups[1].Value, null, line) { Min = v } : new LayoutNeed(kind, m.Groups[1].Value, null, line) { Max = v };
        }
        if ((m = NeedArea.Match(text)).Success && (m.Groups[2].Success || m.Groups[4].Success))
        {
            double? lo = m.Groups[2].Success ? double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : null;
            double? hi = m.Groups[4].Success ? double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : null;
            if (!m.Groups[3].Success && hi != null) { Fail(diags, line, 1, "An area is one number (at least) or a span: 25..30, 25.., ..12."); return null; }
            if (lo is { } a && hi is { } b && a > b) { Fail(diags, line, 1, $"The area's span {Num(a)}..{Num(b)} runs backwards."); return null; }
            return new LayoutNeed(NeedKinds.Area, m.Groups[1].Value, null, line) { Min = lo, Max = hi };
        }
        Fail(diags, line, 1, $"Not a requirement: „{Short(text)}”. A requirement is one of: {NeedForms}.");
        return null;
    }

    /// <summary>A requirement as the text writes it, after <c>need</c>: <c>kitchen ~ living: open</c>.</summary>
    public static string NeedText(LayoutNeed n) => n.Kind switch
    {
        NeedKinds.Adjacent => $"{n.A} ~ {n.B}{(n.Role != null ? $": {n.Role}" : "")}",
        NeedKinds.Apart => $"{n.A} !~ {n.B}",
        NeedKinds.Door or NeedKinds.Over => $"{n.A} {n.Kind} {n.B}",
        NeedKinds.Facade => $"{n.A} facade {string.Join(",", n.Facades)}",
        NeedKinds.Width => $"{n.A} width {Num(n.Min ?? 0)}",
        NeedKinds.Ratio => $"{n.A} ratio {Num(n.Max ?? 1)}",
        NeedKinds.Area => $"{n.A} area {(n.Min is { } a ? Num(a) : "")}{(n.Max is { } b ? $"..{Num(b)}" : "")}",
        _ => n.Kind,
    };

    static void WriteNeeds(StringBuilder sb, Layout l)
    {
        if (l.Brief.Count > 0 || l.BriefRoof != null)
        {
            if (sb.Length > 0) sb.Append('\n');
            foreach (var b in l.Brief) sb.Append("brief ").Append(BriefText(b)).Append('\n');
            if (l.BriefRoof != null) sb.Append("brief roof: ").Append(l.BriefRoof).Append('\n');
        }
        if (l.Needs.Count == 0) return;
        if (sb.Length > 0) sb.Append('\n');
        foreach (var n in l.Needs) sb.Append("need ").Append(NeedText(n)).Append('\n');
    }

    static string Short(string s) => s.Length > 60 ? s[..57] + "…" : s;
    static string Unquote(string s) => s.Length >= 2 && s[0] == '"' && s[^1] == '"' ? s[1..^1] : s;
    static string StripUnit(string s) => Regex.Replace(s, @"\s*(m|m2|m²)$", "", RegexOptions.IgnoreCase);

    /// <summary>The text's statements: comments and blank lines left out, a line whose brackets are still open joined with the next ones.</summary>
    static IEnumerable<(string Text, int Line)> Statements(string text, List<LayoutDiagnostic> diags)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        var buffer = new StringBuilder();
        var start = 0;
        var depth = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            var l = StripComment(lines[i]).Trim();
            if (l.Length == 0 && depth == 0) continue;
            if (buffer.Length == 0) start = i + 1;
            else buffer.Append(' ');
            buffer.Append(l);
            foreach (var c in l) depth += c == '[' ? 1 : c == ']' ? -1 : 0;
            if (depth <= 0)
            {
                yield return (buffer.ToString(), start);
                buffer.Clear();
                depth = 0;
            }
        }
        if (buffer.Length > 0)
        {
            diags.Add(new(start, 1, "A bracket [ is never closed.", true));
            yield return (buffer.ToString(), start);
        }
    }

    static string StripComment(string line)
    {
        var inQuote = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"') inQuote = !inQuote;
            else if (line[i] == '#' && !inQuote) return line[..i];
        }
        return line;
    }

    /// <summary>A text split at <paramref name="sep"/> outside brackets and quotes.</summary>
    static List<string> SplitTop(string s, char sep)
    {
        var o = new List<string>();
        var depth = 0;
        var inQuote = false;
        var from = 0;
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"') inQuote = !inQuote;
            if (inQuote) continue;
            if (c is '[' or '(') depth++;
            else if (c is ']' or ')') depth--;
            else if (c == sep && depth == 0) { o.Add(s[from..i]); from = i + 1; }
        }
        o.Add(s[from..]);
        return o;
    }

    static LayoutSpace? ParseEntry(string id, string rest, int line, List<LayoutDiagnostic> diags, IReadOnlyDictionary<string, string>? aliases = null)
    {
        var words = new List<string>();
        string? name = null;
        foreach (Match w in Regex.Matches(rest, @"""([^""]*)""|(\S+)"))
        {
            if (w.Groups[1].Success) { name = w.Groups[1].Value.Trim(); continue; }
            words.Add(Means(w.Groups[2].Value, aliases) is { } means ? Canonical(means) : w.Groups[2].Value);
        }
        var kind = SpaceKinds.Room;
        if (words.Count > 0 && SpaceKinds.All.Contains(words[0].ToLowerInvariant())) { kind = words[0].ToLowerInvariant(); words.RemoveAt(0); }
        else if (words.Count > 0 && SpaceKinds.OutdoorKinds.Contains(words[0].ToLowerInvariant())) kind = SpaceKinds.Outdoor;
        string? function = null;
        double? target = null;
        double? width = null, ratio = null;
        var locked = false;
        string? style = null;
        foreach (var w in words)
        {
            // What Adjust holds the space to (decision 3588): width=2.70 (its least net width), ratio=1.8 (long side over short), locked.
            var kv = Regex.Match(w, @"^(width|ratio)=(.*)$", RegexOptions.IgnoreCase);
            if (kv.Success)
            {
                if (!double.TryParse(StripUnit(kv.Groups[2].Value), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) || !(x > 0))
                { diags.Add(new(line, 1, $"„{id}”: {kv.Groups[1].Value.ToLowerInvariant()}= takes a positive number, not „{kv.Groups[2].Value}”.", true)); return null; }
                if (kv.Groups[1].Value.Equals("width", StringComparison.OrdinalIgnoreCase)) width = x; else ratio = x;
                continue;
            }
            if (w.Equals("locked", StringComparison.OrdinalIgnoreCase)) { locked = true; continue; }
            var sm = Regex.Match(w, @"^style=(\S+)$", RegexOptions.IgnoreCase);
            if (sm.Success) { style = sm.Groups[1].Value; continue; }
            var num = Regex.Replace(w, @"(m2|m²|sqm)$", "", RegexOptions.IgnoreCase);
            if (double.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
            {
                if (target != null) { diags.Add(new(line, 1, $"„{id}” has two areas: one target net area (m²).", true)); return null; }
                if (!(a > 0)) { diags.Add(new(line, 1, $"„{id}”'s target area must be positive.", true)); return null; }
                target = a;
                continue;
            }
            if (function != null) { diags.Add(new(line, 1, $"„{id}”: „{w}” is not understood (one function; quote a name: \"Living room\").", true)); return null; }
            function = w;
        }
        if (kind == SpaceKinds.Outdoor)
        {
            function = function?.ToLowerInvariant() ?? "terrace";
            if (!SpaceKinds.OutdoorKinds.Contains(function)) { diags.Add(new(line, 1, $"An outdoor space is a {string.Join(", ", SpaceKinds.OutdoorKinds)}, not „{function}”.", true)); return null; }
        }
        return new LayoutSpace(id, kind, function, target, name, line, MinWidth: width, MaxRatio: ratio, Locked: locked) { Style = style };
    }

    /// <summary>A space named only by its id: its kind and function from the usual words (living, bed2, wc, hall, terrace).</summary>
    public static LayoutSpace Guess(string id, int line, IReadOnlyDictionary<string, string>? words = null)
    {
        var stem = Regex.Replace(id, @"[\d_-]+$", "");
        if (Means(stem, words) is { } means)
        {
            var (kind, function) = Known(means);
            return new LayoutSpace(id, kind, function, null, null, line, Declared: false);
        }
        var w = stem.ToLowerInvariant();
        (string Kind, string? Function) g = w switch
        {
            "living" or "lounge" or "livingroom" => (SpaceKinds.Room, "Living"),
            "kitchen" => (SpaceKinds.Room, "Kitchen"),
            "dining" => (SpaceKinds.Room, "Dining"),
            "bed" or "bedroom" or "room" => (SpaceKinds.Room, "Bedroom"),
            "bath" or "bathroom" or "shower" => (SpaceKinds.Room, "Bath"),
            "wc" or "toilet" => (SpaceKinds.Room, "WC"),
            "hall" or "corridor" or "entry" or "lobby" or "landing" => (SpaceKinds.Room, "Circulation"),
            "stair" or "stairs" or "staircase" => (SpaceKinds.Stair, null),
            "storage" or "store" or "pantry" or "closet" => (SpaceKinds.Room, "Storage"),
            "office" or "study" => (SpaceKinds.Room, "Office"),
            "garage" => (SpaceKinds.Room, "Garage"),
            "tech" or "technical" or "boiler" or "utility" => (SpaceKinds.Room, "Technical"),
            "terrace" or "loggia" or "balcony" or "porch" => (SpaceKinds.Outdoor, w),
            _ => (SpaceKinds.Room, null),
        };
        return new LayoutSpace(id, g.Kind, g.Function, null, null, line, Declared: false);
    }

    static IEnumerable<(string Id, int Line)> Named(CutNode? tree, IEnumerable<StoreyOp> ops)
    {
        foreach (var x in Leaves(tree)) if (x.Space != null) yield return (x.Space, x.Line);
        foreach (var op in ops)
        {
            if (op is BlockOp b) yield return (b.Space, b.Line);
            if (op is ShapeOp { Space: { } shapeSpace } so) yield return (shapeSpace, so.Line);
            if (op is EdgeBetweenOp e)
            {
                if (e.A != Outside) yield return (e.A, e.Line);
                if (e.B != Outside) yield return (e.B, e.Line);
            }
        }
    }

    /// <summary>The name for the outside in an edge statement.</summary>
    public const string Outside = "outside";

    public static IEnumerable<CutLeaf> Leaves(CutNode? n)
    {
        if (n is CutLeaf l) yield return l;
        else if (n is CutSplit s) foreach (var p in s.Parts) foreach (var x in Leaves(p)) yield return x;
    }

    static LayoutDiagnostic? Fail(List<LayoutDiagnostic> diags, int line, int col, string m) { diags.Add(new(line, col, m, true)); return null; }

    static StoreyOp? ParseEdge(string what, string role, int line, List<LayoutDiagnostic> diags)
    {
        var m = Regex.Match(what, @"^([\p{L}_][\p{L}\p{N}_-]*)\s*\|\s*([\p{L}_][\p{L}\p{N}_-]*)$");
        if (m.Success) return new EdgeBetweenOp(m.Groups[1].Value, m.Groups[2].Value, role, line);
        m = Regex.Match(what, @"^(x|y)\s*=\s*(.+?)\s+(\S+\s*\.\.\s*\S+)$", RegexOptions.IgnoreCase);
        if (m.Success)
        {
            var at = ParsePos(m.Groups[2].Value, line, diags);
            var span = m.Groups[3].Value;
            var dots = span.IndexOf("..", StringComparison.Ordinal);
            var from = ParsePos(span[..dots], line, diags);
            var to = ParsePos(span[(dots + 2)..], line, diags);
            return at != null && from != null && to != null ? new EdgeLineOp(char.ToLowerInvariant(m.Groups[1].Value[0]), at, from, to, role, line) : null;
        }
        Fail(diags, line, 1, $"An edge is a|b (two spaces, or a space and outside) or a line x=A 1..2, not „{what}”.");
        return null;
    }

    static bool IsShape(string text) => Regex.IsMatch(text, @"^\s*poly\b", RegexOptions.IgnoreCase);

    /// <summary>
    /// A polygon block's points after <c>poly</c>: corners <c>x,y</c> apart by spaces, each coordinate a position (<c>B+1.5,2</c>);
    /// <c>arc x,y</c> a point the side from the corner before to the corner after passes through, bent into an arc.
    /// </summary>
    static List<ShapePoint>? ParseShape(string text, int line, List<LayoutDiagnostic> diags)
    {
        var body = Regex.Replace(text.Trim(), @"^poly\b", "", RegexOptions.IgnoreCase).Trim();
        var tokens = Regex.Split(body, @"\s+").Where(t => t.Length > 0).ToList();
        var pts = new List<ShapePoint>();
        var arc = false;
        foreach (var tk in tokens)
        {
            if (tk.Equals("arc", StringComparison.OrdinalIgnoreCase))
            {
                if (arc) { Fail(diags, line, 1, "Two arc words in a row: arc is followed by the point the arc passes through."); return null; }
                arc = true;
                continue;
            }
            var xy = tk.Split(',');
            if (xy.Length != 2 || xy[0].Length == 0 || xy[1].Length == 0) { Fail(diags, line, 1, $"A polygon's point is x,y with no space (B+1.5,2), not „{tk}”."); return null; }
            var (x, y) = (ParsePos(xy[0], line, diags), ParsePos(xy[1], line, diags));
            if (x == null || y == null) return null;
            if (arc && pts.Count > 0 && pts[^1].Arc) { Fail(diags, line, 1, "An arc runs between two corners: two arc points cannot follow each other."); return null; }
            pts.Add(new ShapePoint(x, y, arc));
            arc = false;
        }
        if (arc) { Fail(diags, line, 1, "arc at the end needs the point the arc passes through."); return null; }
        if (pts.Count > 1 && pts[0].Arc && pts[^1].Arc) { Fail(diags, line, 1, "An arc runs between two corners: two arc points cannot follow each other."); return null; }
        if (pts.Count(p => !p.Arc) < (pts.Any(p => p.Arc) ? 2 : 3)) { Fail(diags, line, 1, "A polygon has three corners or more (two, with an arc between them)."); return null; }
        return pts;
    }

    /// <summary>A polygon block's points as the text writes them, after <c>poly</c>.</summary>
    public static string ShapeText(IEnumerable<ShapePoint> pts) => string.Join("  ", pts.Select(p => (p.Arc ? "arc " : "") + $"{p.X},{p.Y}"));

    static Range2? ParseRange(string text, int line, List<LayoutDiagnostic> diags)
    {
        var parts = SplitTop(text, ',');
        if (parts.Count != 2) { Fail(diags, line, 1, $"A rectangle is x1..x2, y1..y2 (B..C, 1..2), not „{text.Trim()}”."); return null; }
        var o = new Pos?[4];
        for (var k = 0; k < 2; k++)
        {
            var p = parts[k];
            var dots = p.IndexOf("..", StringComparison.Ordinal);
            if (dots < 0) { Fail(diags, line, 1, $"„{p.Trim()}” is a span: from..to."); return null; }
            o[2 * k] = ParsePos(p[..dots], line, diags);
            o[2 * k + 1] = ParsePos(p[(dots + 2)..], line, diags);
        }
        return o.All(x => x != null) ? new Range2(o[0]!, o[1]!, o[2]!, o[3]!) : null;
    }

    /// <summary>A position (<see cref="Pos"/>); null, with an error, when it is not one.</summary>
    public static Pos? ParsePos(string text, int line, List<LayoutDiagnostic> diags)
    {
        var s = text.Trim();
        if (s.Length == 0) { Fail(diags, line, 1, "A position is missing."); return null; }
        var rel = PosRelative.None;
        var i = 0;
        // A leading sign measures from the part's start or end; "-3" alone after a name would be a sum, so only at the start.
        if (s[0] == '+') { rel = PosRelative.FromStart; i = 1; }
        else if (s[0] == '-') { rel = PosRelative.FromEnd; i = 1; }
        var terms = new List<PosTerm>();
        var negative = false;
        var factors = new List<PosFactor>();
        var expectFactor = true;
        while (i < s.Length)
        {
            var c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (expectFactor)
            {
                var m = Regex.Match(s[i..], @"^[\p{L}\p{N}_'.]+");
                if (!m.Success) { Fail(diags, line, i + 1, $"„{s}”: expected a number, an axis or a name at „{s[i..]}”."); return null; }
                var t = m.Value;
                var num = Regex.Match(t, @"^(\d+(?:\.\d*)?|\.\d+)m?$");
                if (num.Success) factors.Add(new PosFactor(double.Parse(num.Groups[1].Value, CultureInfo.InvariantCulture), null, t));
                else if (Regex.IsMatch(t, @"^[\p{L}\p{N}_']+$")) factors.Add(new PosFactor(null, t, t));
                else { Fail(diags, line, i + 1, $"„{t}” is neither a number nor a name."); return null; }
                i += m.Length;
                expectFactor = false;
                continue;
            }
            if (c is '+' or '-')
            {
                terms.Add(new PosTerm(negative, factors));
                factors = [];
                negative = c == '-';
                expectFactor = true;
                i++;
                continue;
            }
            if (c == '*') { expectFactor = true; i++; continue; }
            Fail(diags, line, i + 1, $"„{s}”: „{c}” is not understood in a position (+, - and * only).");
            return null;
        }
        if (expectFactor) { Fail(diags, line, s.Length, $"„{s}” ends too soon."); return null; }
        terms.Add(new PosTerm(negative, factors));
        // A number written as an axis name ("2") stays a name candidate: the plan decides with the axes it has.
        return new Pos(rel, terms);
    }

    /// <summary>A cut tree (<see cref="CutNode"/>); null, with an error, when it is not one.</summary>
    public static CutNode? ParseTree(string text, int line, List<LayoutDiagnostic> diags)
    {
        var p = new TreeParser(text, line, diags);
        var node = p.Node();
        if (node == null) return null;
        p.SkipWs();
        if (!p.End) { Fail(diags, line, p.Col, $"Unexpected „{text[p.At..].Trim()}” after the tree."); return null; }
        return node;
    }

    sealed class TreeParser(string s, int line, List<LayoutDiagnostic> diags)
    {
        public int At;
        public bool End => At >= s.Length;
        public int Col => At + 1;
        public void SkipWs() { while (At < s.Length && char.IsWhiteSpace(s[At])) At++; }

        public CutNode? Node()
        {
            SkipWs();
            if (End) { Fail(diags, line, Col, "A part is missing: a space's id, a cut (x@… [ … ]) or . for nothing."); return null; }
            var col = Col;
            var m = Regex.Match(s[At..], @"^(x|y)\s*@", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                var dir = char.ToLowerInvariant(m.Groups[1].Value[0]);
                At += m.Length;
                var open = s.IndexOf('[', At);
                if (open < 0) { Fail(diags, line, Col, $"The cut {dir}@ needs its parts in brackets: {dir}@B [a, b]."); return null; }
                var positions = new List<Pos>();
                foreach (var t in s[At..open].Split(','))
                    if (ParsePos(t, line, diags) is { } pos) positions.Add(pos);
                    else return null;
                At = open + 1;
                var parts = new List<CutNode>();
                for (;;)
                {
                    var n = Node();
                    if (n == null) return null;
                    parts.Add(n);
                    SkipWs();
                    if (End) { Fail(diags, line, Col, "A bracket [ is never closed."); return null; }
                    if (s[At] == ',') { At++; continue; }
                    if (s[At] == ']') { At++; break; }
                    Fail(diags, line, Col, $"Expected , or ] at „{s[At..].Trim()}”."); return null;
                }
                if (parts.Count != positions.Count + 1)
                {
                    Fail(diags, line, col, $"{dir}@{string.Join(",", positions)} cuts in {positions.Count + 1} parts, but {parts.Count} are given: write one position less than parts ({dir}@1.50,3.00 [a, b, c]).");
                    return null;
                }
                return new CutSplit(dir, positions, parts, line, col);
            }
            if (s[At] == '.') { At++; return new CutLeaf(null, line, col); }
            m = Regex.Match(s[At..], @"^[\p{L}_][\p{L}\p{N}_-]*");
            if (!m.Success) { Fail(diags, line, Col, $"Expected a space's id, a cut (x@ or y@) or . at „{s[At..].Trim()}”."); return null; }
            At += m.Length;
            return new CutLeaf(m.Value, line, col);
        }
    }

    // ─── Writing ─────────────────────────────────────────────────────────

    /// <summary>The layout as text, written the one way (spaces, order and numbers as <see cref="Parse"/> reads them back to the same layout).</summary>
    static void WriteWords(StringBuilder sb, Layout l)
    {
        foreach (var (word, means) in l.Words) sb.Append("function ").Append(word).Append(" = ").Append(means).Append('\n');
    }

    public static string Write(Layout l)
    {
        var sb = new StringBuilder();
        if (l.Title != null) sb.Append("title: ").Append(l.Title).Append('\n');
        if (l.Frame != null) sb.Append("frame: ").Append(FrameText(l.Frame)).Append('\n');
        if (l.Ground != null) sb.Append("ground: ").Append(l.Ground).Append('\n');
        if (l.Shell != null) sb.Append("shell: ").Append(l.Shell).Append('\n');
        WriteWords(sb, l);
        if (l.AxesX.Count > 0) sb.Append("x: ").Append(string.Join(", ", l.AxesX.Select(a => $"{a.Name}={a.Expr}"))).Append('\n');
        if (l.AxesY.Count > 0) sb.Append("y: ").Append(string.Join(", ", l.AxesY.Select(a => $"{a.Name}={a.Expr}"))).Append('\n');
        if (l.Module != DefaultModule) sb.Append("module: ").Append(Mm.Text(l.Module)).Append('\n');
        if (l.Programme.Count > 0)
        {
            if (sb.Length > 0) sb.Append('\n');
            var w = l.Programme.Max(p => p.Id.Length);
            foreach (var p in l.Programme) sb.Append(Entry(p, w)).Append('\n');
        }
        WriteNeeds(sb, l);
        foreach (var a in l.Assigns) sb.Append($"assign {(Regex.IsMatch(a.Storey, @"^[\p{L}\p{N}_.]+$") ? a.Storey : $"\"{a.Storey}\"")} {a.Space}: {string.Join(", ", a.Cells)}").Append('\n');
        foreach (var s in l.Storeys)
        {
            if (sb.Length > 0) sb.Append('\n');
            WriteStorey(sb, s, s.Tree, s.Ops);
        }
        return sb.ToString();
    }

    static void WriteStorey(StringBuilder sb, StoreyLayout s, CutNode? tree, IEnumerable<StoreyOp> ops)
    {
        var name = Regex.IsMatch(s.Name, @"^[\p{L}\p{N}_.]+$") ? s.Name : $"\"{s.Name}\"";
        if (tree != null)
        {
            sb.Append(name);
            if (s.Region is { } r) sb.Append(" (").Append(Range(r)).Append(')');
            sb.Append(": ").Append(Tree(tree)).Append('\n');
        }
        foreach (var op in ops)
            sb.Append(op switch
            {
                BlockOp b => $"{name} + {b.Space}: {Range(b.Range)}",
                ClearOp c => $"{name} - {Range(c.Range)}",
                ShapeOp { Space: { } sp } sh => $"{name} + {sp}: poly {ShapeText(sh.Points)}",
                ShapeOp sh => $"{name} - poly {ShapeText(sh.Points)}",
                EdgeBetweenOp e => $"{name} edge {e.A}|{e.B}: {e.Role}",
                EdgeLineOp e => $"{name} edge {e.Dir}={e.At} {e.From}..{e.To}: {e.Role}",
                _ => "",
            }).Append('\n');
    }

    /// <summary>A programme entry as a line: <c>living = room Living 28 "Living room"</c>.</summary>
    public static string Entry(LayoutSpace p, int pad = 0)
    {
        var parts = new List<string> { p.Id.PadRight(pad), "=", p.Kind };
        if (p.Function is { Length: > 0 } f) parts.Add(f);
        if (p.Target is { } t) parts.Add(Num(t));
        if (p.MinWidth is { } mw) parts.Add($"width={Num(mw)}");
        if (p.MaxRatio is { } mr) parts.Add($"ratio={Num(mr)}");
        if (p.Locked) parts.Add("locked");
        if (p.Style is { Length: > 0 } st) parts.Add($"style={st}");
        if (p.Name is { } n) parts.Add($"\"{n}\"");
        return string.Join(" ", parts);
    }

    public static string Range(Range2 r) => $"{r.X1}..{r.X2}, {r.Y1}..{r.Y2}";

    public static string Tree(CutNode n) => n switch
    {
        CutLeaf l => l.Space ?? ".",
        CutSplit s => $"{s.Dir}@{string.Join(",", s.At)} [{string.Join(", ", s.Parts.Select(Tree))}]",
        _ => "",
    };

    /// <summary>
    /// The layout written as blocks only (what an editor writes back, stage 2): each storey's cells as rectangles per space, on
    /// the axes' names where a side lies on one, else in metres; the programme, axes and edges as they are.
    /// </summary>
    public static string WriteBlocks(Layout l, LayoutPlan plan)
    {
        var sb = new StringBuilder();
        if (l.Title != null) sb.Append("title: ").Append(l.Title).Append('\n');
        if (l.Frame != null) sb.Append("frame: ").Append(FrameText(l.Frame)).Append('\n');
        if (l.Ground != null) sb.Append("ground: ").Append(l.Ground).Append('\n');
        WriteWords(sb, l);
        if (l.AxesX.Count > 0) sb.Append("x: ").Append(string.Join(", ", l.AxesX.Select(a => $"{a.Name}={a.Expr}"))).Append('\n');
        if (l.AxesY.Count > 0) sb.Append("y: ").Append(string.Join(", ", l.AxesY.Select(a => $"{a.Name}={a.Expr}"))).Append('\n');
        if (l.Module != DefaultModule) sb.Append("module: ").Append(Mm.Text(l.Module)).Append('\n');
        if (l.Programme.Count > 0)
        {
            if (sb.Length > 0) sb.Append('\n');
            var w = l.Programme.Max(p => p.Id.Length);
            foreach (var p in l.Programme) sb.Append(Entry(p, w)).Append('\n');
        }
        WriteNeeds(sb, l);
        foreach (var s in plan.Storeys)
        {
            if (sb.Length > 0) sb.Append('\n');
            // A shaped storey (poly blocks) is written as given: its polygons are not cells.
            if (s.Shape != null) { WriteStorey(sb, s.Source, s.Source.Tree, s.Source.Ops); continue; }
            var blocks = new List<StoreyOp>();
            foreach (var sp in s.Spaces)
                foreach (var (x1, y1, x2, y2) in sp.Rects)
                    blocks.Add(new BlockOp(sp.Space.Id, new Range2(plan.PosOf('x', x1), plan.PosOf('x', x2), plan.PosOf('y', y1), plan.PosOf('y', y2)), 0));
            WriteStorey(sb, s.Source with { Region = null }, null, blocks.Concat(s.Source.Ops.Where(o => o is EdgeBetweenOp or EdgeLineOp)));
        }
        return sb.ToString();
    }
}
