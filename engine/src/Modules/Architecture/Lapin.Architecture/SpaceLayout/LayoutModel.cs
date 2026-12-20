using System.Globalization;
using System.Text;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// A space layout (docs/plan-space-layout.md, decisions 3581–3591, stage 1): the structure's axes, a module for everything
/// else (10 cm by default), a programme of spaces (rooms, the stair, outdoor spaces) and, per storey, the cells each space
/// takes, written as a cut tree and/or blocks. Lapin's own code (MIT); the text is read by <see cref="LayoutText"/>, the
/// cells, segments, roles and the silhouette are worked out by <see cref="LayoutPlan"/>.
/// </summary>
public sealed record Layout(
    string? Title,
    IReadOnlyList<LayoutAxis> AxesX,
    IReadOnlyList<LayoutAxis> AxesY,
    long Module,
    IReadOnlyList<LayoutSpace> Programme,
    IReadOnlyList<StoreyLayout> Storeys,
    IReadOnlyList<LayoutDiagnostic> Diagnostics)
{
    public bool Ok => !Diagnostics.Any(d => d.Error);
    public IEnumerable<LayoutDiagnostic> Errors => Diagnostics.Where(d => d.Error);
    public IEnumerable<LayoutDiagnostic> Warnings => Diagnostics.Where(d => !d.Error);
    public LayoutSpace? Space(string id) => Programme.FirstOrDefault(s => s.Id == id);
    /// <summary>The requirements (<c>need …</c> lines, stage 4): checked against the layout by <see cref="LayoutChecks"/>, in the text's order.</summary>
    public IReadOnlyList<LayoutNeed> Needs { get; init; } = [];
    /// <summary>The brief, summarised (<c>brief P: …</c> lines): what each storey is asked to hold, checked by <see cref="LayoutChecks"/> (level <c>brief</c>).</summary>
    public IReadOnlyList<LayoutBrief> Brief { get; init; } = [];
    /// <summary>The roof the brief asks for (<c>brief roof: hipped</c>), if any: said, not checked (the roof is the build's rules).</summary>
    public string? BriefRoof { get; init; }
    public IReadOnlyList<LayoutAxis> Axes(char dir) => dir == 'x' ? AxesX : AxesY;
    /// <summary>The project's shell the layout is drawn from (<c>shell: Body</c>, docs/plan-shell-volume.md §2.5, stage 5): its outline, axes and knives are the shell's, the text adds the rest.</summary>
    public string? Shell { get; init; }
    /// <summary>The shell's cells given to spaces (<c>assign P living: B.1, B.2</c>), with a <c>shell:</c> line only.</summary>
    public IReadOnlyList<LayoutAssign> Assigns { get; init; } = [];
    /// <summary>Where the layout's grid lies in the project (<c>frame: 60, 0, 23.5</c> or <c>frame: ucs</c>); null: on the project's own x and y.</summary>
    public LayoutFrame? Frame { get; init; }
    /// <summary>The layout's storey at the project's ±0.00 (<c>ground: P1</c>): the storeys written before it are built down from it, into the basements; null: the first storey, or one named as a project storey.</summary>
    public string? Ground { get; init; }
    /// <summary>The layout's own words for functions (<c>function soverom = Bedroom</c>): each read as the word it means, anywhere a function or an id is.</summary>
    public IReadOnlyDictionary<string, string> Words { get; init; } = new Dictionary<string, string>();
}

/// <summary>
/// Where a layout's grid lies in the project's plan: its origin (the layout's 0,0) at <paramref name="X"/>, <paramref name="Y"/> (m)
/// and its x axis turned <paramref name="Angle"/> degrees anticlockwise from the project's; with <paramref name="Ucs"/> the
/// project's user coordinate system (its origin and angle, read each time), so a layout follows a turned site. The layout's text,
/// cells and checks stay in its own square grid; the build, the drawing over the plan and the façades turn it.
/// </summary>
public sealed record LayoutFrame(bool Ucs, double X, double Y, double Angle, int Line)
{
    /// <summary>A point of the layout (m) in the project's plan, for a frame resolved to its origin and angle.</summary>
    public static (double X, double Y) Place(double x, double y, (double X, double Y, double Angle) f)
    {
        var a = f.Angle * Math.PI / 180;
        var (c, s) = (Math.Cos(a), Math.Sin(a));
        return (f.X + x * c - y * s, f.Y + x * s + y * c);
    }
}

/// <summary>A shell's cells given to a space on a storey (its name in the project, or L1, L2… from the shell's lowest storey).</summary>
public sealed record LayoutAssign(string Storey, string Space, IReadOnlyList<string> Cells, int Line);

/// <summary>An axis of the structure: its name ("B", "2") and where it lies, as written (worked out by <see cref="LayoutPlan"/>, with the notebook's values).</summary>
public sealed record LayoutAxis(string Name, Pos Expr, int Line);

/// <summary>The kinds of space: a room, the stair (a block through the floors) and an outdoor space (decision 3591).</summary>
public static class SpaceKinds
{
    public const string Room = "room", Stair = "stair", Outdoor = "outdoor";
    public static readonly string[] All = [Room, Stair, Outdoor];
    /// <summary>The kinds of outdoor space (decision 3591).</summary>
    public static readonly string[] OutdoorKinds = ["terrace", "loggia", "balcony", "porch"];
    /// <summary>Whether a space of this kind is inside the building (in the silhouette).</summary>
    public static bool Inside(string kind) => kind != Outdoor;
}

/// <summary>
/// A programme entry: its id (what the layout names it by), kind, function (a room's, or an outdoor space's kind), target net
/// area (m²) and name. <paramref name="Declared"/> false: named in a storey only, its kind and function guessed from its id.
/// What Adjust (<see cref="LayoutAdjust"/>, decision 3588) holds it to beyond the defaults by function: <paramref name="MinWidth"/>
/// (<c>width=2.70</c>), <paramref name="MaxRatio"/> (<c>ratio=1.8</c>) and <paramref name="Locked"/> (<c>locked</c>: its lines stay).
/// </summary>
public sealed record LayoutSpace(string Id, string Kind, string? Function, double? Target, string? Name, int Line, bool Declared = true,
    double? MinWidth = null, double? MaxRatio = null, bool Locked = false)
{
    /// <summary>A style of the project (<c>style=glazed-south</c>, docs/plan-shell-volume.md §2.5): its rules for this space's doors and windows.</summary>
    public string? Style { get; init; }
    /// <summary>The name the room is given: its own, else its function, else its id.</summary>
    public string DisplayName => Name ?? (Kind == SpaceKinds.Outdoor ? Cap(Function ?? "terrace") : Function is { Length: > 0 } f ? f : Kind == SpaceKinds.Stair ? "Stair" : Id);
    /// <summary>The function written on the room (IfcSpace ObjectType).</summary>
    public string RoomFunction => Kind switch
    {
        SpaceKinds.Stair => Function ?? "Circulation",
        SpaceKinds.Outdoor => Cap(Function ?? "terrace"),
        _ => Function ?? "",
    };
    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}

/// <summary>One storey's layout: its name ("P", "E"), its region (the axes' extent unless given), its cut tree and its other statements in order.</summary>
public sealed record StoreyLayout(string Name, Range2? Region, CutNode? Tree, IReadOnlyList<StoreyOp> Ops, int Line);

/// <summary>A cut tree's node: a space (or nothing), or a region cut in parts.</summary>
public abstract record CutNode(int Line, int Col);
/// <summary>A part given to a space; <paramref name="Space"/> null: left empty (outside the building).</summary>
public sealed record CutLeaf(string? Space, int Line, int Col) : CutNode(Line, Col);
/// <summary>A region cut by lines across <paramref name="Dir"/> ('x': vertical lines at these x, parts west to east; 'y': horizontal lines, parts south to north).</summary>
public sealed record CutSplit(char Dir, IReadOnlyList<Pos> At, IReadOnlyList<CutNode> Parts, int Line, int Col) : CutNode(Line, Col);

/// <summary>A rectangle in layout coordinates: x from <paramref name="X1"/> to <paramref name="X2"/>, y from <paramref name="Y1"/> to <paramref name="Y2"/>.</summary>
public sealed record Range2(Pos X1, Pos X2, Pos Y1, Pos Y2);

/// <summary>What a storey says after its tree, in order.</summary>
public abstract record StoreyOp(int Line);
/// <summary><c>P + hall: B..C, 1..2</c>: the rectangle's cells given to a space (taken from whoever had them): blocks, L and T shapes.</summary>
public sealed record BlockOp(string Space, Range2 Range, int Line) : StoreyOp(Line);
/// <summary><c>P - C..D, 2..3</c>: the rectangle's cells left empty.</summary>
public sealed record ClearOp(Range2 Range, int Line) : StoreyOp(Line);

/// <summary>
/// A point of a polygon block: a corner at <paramref name="X"/>, <paramref name="Y"/>, or (<paramref name="Arc"/>) a point an arc
/// passes through on its way from the corner before it to the corner after it (the first corner after the last).
/// </summary>
public sealed record ShapePoint(Pos X, Pos Y, bool Arc);

/// <summary>
/// <c>P + tower: poly C,2  D,2  arc D+1.5,3.5  D,5  C,5</c>: a polygon given to a space (taken from whoever had it), its sides
/// straight or arcs; with no space (<c>P - poly …</c>) left empty: a cut corner, a leaning side, a round tower, a curved wall. A
/// storey with one is worked out as polygons (<see cref="StoreyPlan.Shape"/>), its areas exact, its walls on the polygons' sides.
/// </summary>
public sealed record ShapeOp(string? Space, IReadOnlyList<ShapePoint> Points, int Line) : StoreyOp(Line);
/// <summary><c>P edge living|kitchen: open</c>: every piece between two spaces (or a space and <c>outside</c>) given a role.</summary>
public sealed record EdgeBetweenOp(string A, string B, string Role, int Line) : StoreyOp(Line);
/// <summary><c>P edge x=A 1..2: glazed</c>: the pieces on a line, between two positions along it, given a role.</summary>
public sealed record EdgeLineOp(char Dir, Pos At, Pos From, Pos To, string Role, int Line) : StoreyOp(Line);

/// <summary>
/// A requirement (docs/plan-space-layout.md §1.7, decision 3587, stage 4): a <c>need …</c> line, checked (✓/✗) against the layout,
/// never an input to draw. <see cref="A"/> and <see cref="B"/> name a space by its id, or every space of a function (bedroom,
/// bath, wc), or <c>outside</c>:
/// <code>
/// need kitchen ~ living          they share a side (on some storey)
/// need kitchen ~ living: open    … a side with that role (open, partition, structural, glazed, railing, shell)
/// need bed1 !~ kitchen           they share no side
/// need wc door hall              a side a door fits in (a wall, open or glazed piece at least 0.90 m long, indicative)
/// need living facade S           on the south façade (N, NE, E, SE, S, SW, W, NW; S,W: either), true north counted
/// need bath over bath            on each storey it is on above another, over it on the storey below (stacked)
/// need hall width 1.20           its narrowest part at least so wide (net, inside the walls)
/// need living area 25..30        its net area within (area 25: at least; area ..12: at most)
/// need bed1 ratio 1.5            its long side at most so many times its short side
/// </code>
/// </summary>
public sealed record LayoutNeed(string Kind, string A, string? B, int Line)
{
    public string? Role { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public IReadOnlyList<string> Facades { get; init; } = [];
    /// <summary>The line as the text writes it, without <c>need</c>.</summary>
    public override string ToString() => LayoutText.NeedText(this);
}

/// <summary>
/// One storey of the brief, summarised (docs/plan-space-layout.md, stage 6 follow-up): what the person asked that storey to
/// hold, by function and count, with a target net area when the brief states one. Written by the notebook's prompt (the model
/// summarises the brief, the code compares) or by hand, and checked against the layout's spaces:
/// <code>
/// brief P: living 28, kitchen, bath, hall, stair
/// brief E: 2 bedroom 13, bath, hall, stair, terrace
/// brief roof: hipped
/// </code>
/// </summary>
public sealed record LayoutBrief(string Storey, IReadOnlyList<BriefItem> Items, int Line);

/// <summary>
/// What a brief asks for on a storey: <paramref name="Count"/> spaces of a kind and function (the word as written, read as an id
/// is: bedroom, bath, shower, wc, hall, study, stair, terrace), each about <paramref name="Area"/> m² net when given.
/// <paramref name="Function"/> null for a stair, or an outdoor space of any kind (<c>outdoor</c>).
/// </summary>
public sealed record BriefItem(string Word, string Kind, string? Function, int Count, double? Area)
{
    /// <summary>Circulation is asked "at least": a hall and a landing both meet "hall".</summary>
    public bool AtLeast => Kind == SpaceKinds.Room && string.Equals(Function, "Circulation", StringComparison.OrdinalIgnoreCase);
}

/// <summary>The kinds of requirement.</summary>
public static class NeedKinds
{
    public const string Adjacent = "adjacent", Apart = "apart", Door = "door", Facade = "facade", Over = "over", Width = "width", Area = "area", Ratio = "ratio";
    public static readonly string[] All = [Adjacent, Apart, Door, Facade, Over, Width, Area, Ratio];
    /// <summary>The compass points a façade is named by, clockwise from north (degrees).</summary>
    public static readonly (string Name, double Bearing)[] Compass = [("N", 0), ("NE", 45), ("E", 90), ("SE", 135), ("S", 180), ("SW", 225), ("W", 270), ("NW", 315)];
}

/// <summary>A problem found in the text: an error stops the layout, a warning says what was guessed or looks wrong.</summary>
public sealed record LayoutDiagnostic(int Line, int Col, string Message, bool Error)
{
    public override string ToString() => Line > 0 ? $"{(Error ? "Error" : "Warning")} at line {Line}: {Message}" : $"{(Error ? "Error" : "Warning")}: {Message}";
}

/// <summary>The roles a segment has (decision 3582).</summary>
public static class SegmentRoles
{
    public const string Shell = "shell", Structural = "structural", Partition = "partition", Open = "open", Glazed = "glazed", Railing = "railing", None = "none";
    public static readonly string[] All = [Shell, Structural, Partition, Open, Glazed, Railing, None];
    /// <summary>The roles that become a wall (of the role's type).</summary>
    public static bool IsWall(string role) => role is Shell or Structural or Partition;
}

/// <summary>
/// A position along x or y: a sum of terms, each a number (metres), an axis's name or a value given by the notebook (a name),
/// times numbers; a leading <c>+</c> or <c>-</c> measures from the start or the end of the part being cut (in an axis line,
/// from the axis before). Numbers are snapped to the layout's module, axes are kept exact.
/// </summary>
public sealed record Pos(PosRelative Relative, IReadOnlyList<PosTerm> Terms)
{
    public override string ToString()
    {
        var sb = new StringBuilder();
        if (Relative == PosRelative.FromStart) sb.Append('+');
        else if (Relative == PosRelative.FromEnd) sb.Append('-');
        for (var i = 0; i < Terms.Count; i++)
        {
            var t = Terms[i];
            if (i > 0) sb.Append(t.Negative ? '-' : '+');
            else if (t.Negative && Relative == PosRelative.None) sb.Append('-');
            sb.Append(string.Join("*", t.Factors.Select(f => f.ToString())));
        }
        return sb.ToString();
    }
}

public enum PosRelative { None, FromStart, FromEnd }

/// <summary>A product of factors, added or taken away.</summary>
public sealed record PosTerm(bool Negative, IReadOnlyList<PosFactor> Factors);

/// <summary>A number (as written) or a name (an axis, or a notebook's value).</summary>
public sealed record PosFactor(double? Number, string? Name, string Text)
{
    public override string ToString() => Text;
}

/// <summary>Millimetres, the unit layout coordinates are held in (whole numbers: cells compare exactly).</summary>
public static class Mm
{
    public static long Of(double metres) => (long)Math.Round(metres * 1000.0, MidpointRounding.AwayFromZero);
    public static double M(long mm) => mm / 1000.0;
    public static string Text(long mm) => (mm / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
}
