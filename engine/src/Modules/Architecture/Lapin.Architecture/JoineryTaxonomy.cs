using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A door's or window's classification, kept apart from its geometry (forum topic 313, decision 943): its
/// <see cref="Category"/> (door, window, assembly, curtain-wall), its <see cref="Family"/> within it (a door's hinged,
/// pivot, sliding, pocket, folding, specialty, opening; a window's fixed, casement, awning, hopper, sliding, pivot,
/// double-hung, specialty, opening; an assembly's assembly), its <see cref="Subtype"/> (the taxonomy's code, D-01…, W-90)
/// and how it is worked (<see cref="OperationMode"/>: manual or automatic, a motorised window's too). A type without one
/// is classified from its panels on every ask (<see cref="JoineryTaxonomy.Derive"/>), so a type made before has one too.
/// </summary>
public sealed record JoineryClass(string Category, string Family, string? Subtype = null, string? OperationMode = null);

/// <summary>
/// One of a type's plan symbols (decision 943): <see cref="Name"/>, the user's saved symbol (<see cref="Symbol"/>, a
/// <c>LapinSymbol</c>'s id; null: Lapin's own symbol), drawn at the opening's middle on the wall's centre plane, its +Y
/// towards the side the leaves open to, mirrored with the element; <see cref="Fit"/>: stretched along the wall to the
/// opening's width. <see cref="Lods"/>: the levels of development whose plans draw it (100, 200, 300; 300 stands for 350
/// and 400 too); a level no symbol names draws Lapin's.
/// </summary>
public sealed record JoineryPlanSymbol(string Name, string? Symbol = null, int[]? Lods = null, bool Fit = false);

/// <summary>
/// One of a type's 3D models (decision 943, the data model of stage 2): <see cref="Source"/> "builtin" (Lapin's body) or
/// "box" (the opening's box), for the levels it names. The body does not switch by it yet (docs/plan-views-and-joinery.md §10).
/// </summary>
public sealed record JoineryModel(string Name, string Source = "builtin", int[]? Lods = null);

/// <summary>A type's representations (decision 943): its plan symbols and its 3D models, each for the levels it names.</summary>
public sealed record JoineryRepresentations(JoineryPlanSymbol[]? Plan = null, JoineryModel[]? Models = null);

/// <summary>
/// The classification of doors and windows (forum topic 313, after the poster's door and window taxonomies, decision 943):
/// the categories, each one's families with their codes, which operation properties apply to a family (applicable,
/// conditional, not applicable: a field that does not apply is not shown), the panel operations a family's configurator
/// offers, and a type's classification worked out from its panels when it has none of its own.
/// </summary>
public static class JoineryTaxonomy
{
    public static readonly string[] Categories = ["door", "window", "assembly", "curtain-wall"];

    public static readonly string[] OperationModes = ["manual", "automatic"];

    /// <summary>The operation properties of doors and of windows, in the taxonomy's order.</summary>
    public static readonly string[] DoorProperties = ["acting", "handing", "swingDirection", "operationMode"];
    public static readonly string[] WindowProperties = ["handing", "openingDirection", "axis", "operationMode"];

    public sealed record Family(string Key, string Label, (string Code, string Label)[] Subtypes, string[] Applies, string[]? Operations);

    const string A = "applicable", C = "conditional", N = "na";

    static readonly string[] DoorLeaves = ["swing-left", "swing-right", "double-acting-left", "double-acting-right"];

    /// <summary>A door's families: their codes, the matrix's row (acting, handing, swing direction, operation mode), the leaves they offer (null: every one).</summary>
    public static readonly Family[] DoorFamilies =
    [
        new("hinged", "Hinged & swinging", [("D-01", "Single swing"), ("D-02", "Double swing (equal leaves)"), ("D-03", "Uneven double (leaf-and-a-half)"), ("D-04", "Opposing double"), ("D-05", "French / glazed swing")], [A, A, A, A], DoorLeaves),
        new("pivot", "Pivot", [("D-10", "Centre pivot"), ("D-11", "Offset pivot"), ("D-12", "Double pivot")], [A, C, C, A], DoorLeaves),
        new("sliding", "Sliding", [("D-20", "Single-track sliding"), ("D-21", "Sliding glass"), ("D-22", "Bypass sliding"), ("D-23", "Surface-mounted barn door"), ("D-24", "Multi-panel sliding")], [N, N, N, A],
            ["door-sliding-left", "door-sliding-right", "lift-slide-left", "lift-slide-right", "tilt-slide-left", "tilt-slide-right"]),
        new("pocket", "Pocket", [("D-30", "Single pocket"), ("D-31", "Double pocket"), ("D-32", "Telescopic pocket")], [N, N, N, A], ["door-sliding-left", "door-sliding-right"]),
        new("folding", "Folding", [("D-40", "Single bi-fold"), ("D-41", "Double bi-fold"), ("D-42", "Accordion multi-panel folding")], [N, N, N, A], ["folding-left", "folding-right"]),
        new("specialty", "Specialty", [("D-50", "Revolving door"), ("D-51", "Overhead / garage / roll-up door")], [C, C, C, A], null),
        new("opening", "Opening", [("D-60", "Opening")], [N, N, N, N], []),
        new("assembly", "Door / window assembly", [("D-70", "Custom configuration")], [C, C, C, C], null),
    ];

    /// <summary>A window's families: their codes, the matrix's row (handing, opening direction, axis, operation mode), the sashes they offer (null: every one).</summary>
    public static readonly Family[] WindowFamilies =
    [
        new("fixed", "Fixed", [("W-01", "Single fixed pane (picture window)"), ("W-02", "Multi-light fixed"), ("W-03", "Fixed corner")], [N, N, N, N], ["fixed"]),
        new("casement", "Casement", [("W-10", "Single casement"), ("W-11", "Double casement (equal sashes)"), ("W-12", "Tilt-and-turn"), ("W-13", "Casement with fixed light")], [A, A, A, A],
            ["fixed", "side-left", "side-right", "tilt-turn-left", "tilt-turn-right"]),
        new("awning", "Awning", [("W-20", "Single awning"), ("W-21", "Stacked multiple awning"), ("W-22", "Awning with fixed light")], [N, A, A, A], ["fixed", "top-hung"]),
        new("hopper", "Hopper", [("W-30", "Single hopper"), ("W-31", "Stacked multiple hopper"), ("W-32", "Hopper with fixed light")], [N, A, A, A], ["fixed", "bottom-hung"]),
        new("sliding", "Sliding", [("W-40", "Two-panel sliding"), ("W-41", "Three-panel sliding"), ("W-42", "Bypass sliding")], [C, N, N, A], ["fixed", "sliding-left", "sliding-right"]),
        new("pivot", "Pivot", [("W-50", "Horizontal centre pivot"), ("W-51", "Vertical centre pivot"), ("W-52", "Offset pivot")], [C, C, A, A], ["fixed", "pivot-horizontal", "pivot-vertical"]),
        new("double-hung", "Double hung", [("W-60", "Single hung"), ("W-61", "Double hung"), ("W-62", "Tilt-wash double hung")], [N, N, N, A], ["fixed", "sliding-vertical"]),
        new("specialty", "Specialty", [("W-70", "Round / circular"), ("W-71", "Arched"), ("W-72", "Custom shape"), ("W-73", "Louvre")], [C, C, C, C], null),
        new("opening", "Opening", [("W-80", "Opening")], [N, N, N, N], ["fixed"]),
        new("assembly", "Window / door assembly", [("W-90", "Custom configuration (bay, bow, window wall)")], [C, C, C, C], null),
    ];

    /// <summary>A door's or a window's families.</summary>
    public static Family[] FamiliesOf(bool door) => door ? DoorFamilies : WindowFamilies;

    /// <summary>The families a category offers a door type or a window type: an assembly is one family, a curtain wall's door or window any but that.</summary>
    public static IEnumerable<Family> FamiliesIn(string category, bool door) =>
        category == "assembly" ? FamiliesOf(door).Where(f => f.Key == "assembly") : FamiliesOf(door).Where(f => f.Key != "assembly");

    /// <summary>The categories a door type or a window type may be filed under: its own, an assembly, a curtain wall's.</summary>
    public static IEnumerable<string> CategoriesOf(bool door) => [door ? "door" : "window", "assembly", "curtain-wall"];

    public static Family? FamilyOf(bool door, string? key) => FamiliesOf(door).FirstOrDefault(f => f.Key == key);

    /// <summary>Whether an operation property applies to a family: applicable, conditional or na (not to be filled in).</summary>
    public static string Applies(bool door, string family, string property)
    {
        var f = FamilyOf(door, family) ?? throw new CommandException($"„{family}” is not a family of {(door ? "doors" : "windows")}.");
        var i = Array.IndexOf(door ? DoorProperties : WindowProperties, property);
        return i < 0 ? N : f.Applies[i];
    }

    /// <summary>The classification a type has: its own, else the one its panels make.</summary>
    public static JoineryClass Of(JoinerySpec s, bool curtainDoor = false) => s.Classification ?? Derive(s, curtainDoor);

    /// <summary>Why a classification cannot be a door type's or a window type's; null when it can.</summary>
    public static string? Problem(JoineryClass c, bool door)
    {
        if (!CategoriesOf(door).Contains(c.Category)) return $"A {(door ? "door" : "window")} type is filed as {string.Join(", ", CategoriesOf(door))}.";
        var f = FamiliesIn(c.Category, door).FirstOrDefault(x => x.Key == c.Family);
        if (f == null) return $"„{c.Family}” is not a family of the {c.Category} category: {string.Join(", ", FamiliesIn(c.Category, door).Select(x => x.Key))}.";
        if (c.Subtype != null && f.Subtypes.All(s => s.Code != c.Subtype)) return $"„{c.Subtype}” is not a code of the {f.Key} family: {string.Join(", ", f.Subtypes.Select(s => s.Code))}.";
        if (c.OperationMode != null)
        {
            if (!OperationModes.Contains(c.OperationMode)) return "The operation mode is manual or automatic.";
            if (Applies(door, f.Key, "operationMode") == N) return $"A {f.Label.ToLowerInvariant()} {(door ? "door" : "window")} has no operation mode.";
        }
        return null;
    }

    /// <summary>A classification as a command gives it ({category, family, subtype?, operationMode?}); null for null; refused when it is not one.</summary>
    public static JoineryClass? Read(JsonNode? n, bool door)
    {
        if (n is null) return null;
        if (n is not JsonObject o) throw new CommandException("A classification is {category, family, subtype?, operationMode?}.");
        var c = new JoineryClass(((string?)o["category"])?.Trim() ?? (door ? "door" : "window"), ((string?)o["family"])?.Trim() ?? "",
            ((string?)o["subtype"])?.Trim() is { Length: > 0 } st ? st : null, ((string?)o["operationMode"])?.Trim() is { Length: > 0 } om ? om : null);
        return Problem(c, door) is { } p ? throw new CommandException(p) : c;
    }

    /// <summary>
    /// A type's classification from what it is made of (a type with none of its own, a type made before decision 943): a door
    /// by its leaves (a garage door a specialty one, sliding, folding, swinging; frameless glass on pivots or a floor spring a
    /// pivot door; leaves of several kinds an assembly), a window by its sashes (a bay an assembly; a round or shaped outline a
    /// specialty one; then double hung, sliding, pivot, casement, awning, hopper, fixed); a curtain wall's door in that category.
    /// </summary>
    public static JoineryClass Derive(JoinerySpec s, bool curtainDoor = false)
    {
        var panels = Joinery.Normalised(s);
        var c = s.IsDoor ? DoorClass(s, panels) : WindowClass(s, panels);
        return curtainDoor && c.Category != "assembly" ? c with { Category = "curtain-wall" } : c;
    }

    static JoineryClass DoorClass(JoinerySpec s, List<JoineryPanel> panels)
    {
        var leaves = panels.Where(p => Joinery.IsDoorLeaf(p.Operation)).ToList();
        if (leaves.Count == 0) return new("door", "opening", "D-60");
        if (leaves.Any(p => GarageDoors.Is(p.Operation))) return new("door", "specialty", "D-51");
        static string KindOf(string op) => op.StartsWith("swing", StringComparison.Ordinal) || op.StartsWith("double-acting", StringComparison.Ordinal) ? "hinged"
            : op.StartsWith("folding", StringComparison.Ordinal) ? "folding" : "sliding";
        var kinds = leaves.Select(p => KindOf(p.Operation)).Distinct().ToList();
        if (kinds.Count > 1) return new("assembly", "assembly", "D-70");
        var glazed = leaves.All(p => Joinery.InfillOf(p) == "glass");
        switch (kinds[0])
        {
            case "folding": return new("door", "folding", leaves.Count switch { 1 => "D-40", 2 => "D-41", _ => "D-42" });
            case "sliding": return new("door", "sliding", leaves.Count > 1 ? "D-24" : glazed || leaves.Any(p => Joinery.LiftSlides(p.Operation)) ? "D-21" : "D-20");
        }
        if (s.Frameless is { Fixing: "pivot" or "floor-spring" }) return new("door", "pivot", leaves.Count > 1 ? "D-12" : "D-11");
        if (leaves.Count == 1) return new("door", "hinged", glazed ? "D-05" : "D-01");
        if (glazed) return new("door", "hinged", "D-05");
        var widths = leaves.Select(p => { var r = Joinery.PanelRect(s, p); return r.X1 - r.X0; }).ToList();
        return new("door", "hinged", widths.Max() - widths.Min() < 0.01 ? "D-02" : "D-03");
    }

    static JoineryClass WindowClass(JoinerySpec s, List<JoineryPanel> panels)
    {
        if (BayWindows.Projecting(s)) return new("assembly", "assembly", "W-90");
        var shape = s.Shape?.Kind ?? "rect";
        if (shape == "circle") return new("window", "specialty", "W-70");
        if (shape == "outline") return new("window", "specialty", "W-72");
        if (shape != "rect") return new("window", "specialty", "W-71");
        var ops = panels.Select(p => p.Operation).ToList();
        int Count(Func<string, bool> f) => ops.Count(f);
        var fixedToo = ops.Contains("fixed");
        // A louvred window (forum topic 408, decision 1569): its banks, with fixed lights or alone.
        if (ops.Any(LouvreBanks.Is) && ops.All(o => o == "fixed" || LouvreBanks.Is(o))) return new("window", "specialty", "W-73");
        if (ops.Contains("sliding-vertical")) return new("window", "double-hung", Count(o => o == "sliding-vertical") > 1 ? "W-61" : "W-60");
        if (ops.Any(o => o is "sliding-left" or "sliding-right")) return new("window", "sliding", panels.Count >= 3 ? "W-41" : "W-40");
        if (ops.Contains("pivot-horizontal")) return new("window", "pivot", "W-50");
        if (ops.Contains("pivot-vertical")) return new("window", "pivot", "W-51");
        if (ops.Any(o => o.StartsWith("tilt-turn", StringComparison.Ordinal))) return new("window", "casement", "W-12");
        if (ops.Any(o => o.StartsWith("side-", StringComparison.Ordinal)))
            return new("window", "casement", fixedToo ? "W-13" : Count(o => o.StartsWith("side-", StringComparison.Ordinal)) > 1 ? "W-11" : "W-10");
        if (ops.Contains("top-hung")) return new("window", "awning", fixedToo ? "W-22" : Count(o => o == "top-hung") > 1 ? "W-21" : "W-20");
        if (ops.Contains("bottom-hung")) return new("window", "hopper", fixedToo ? "W-32" : Count(o => o == "bottom-hung") > 1 ? "W-31" : "W-30");
        return new("window", "fixed", panels.Count > 1 ? "W-02" : "W-01");
    }

    // ── The link to the geometry (forum topic 325, decision 957) ────────

    /// <summary>
    /// The codes the panels tell apart (<see cref="Derive"/> gives them from the panels alone): a classification with one of these
    /// is checked against what the panels make. The others (a centre or offset pivot on framed leaves, an opposing double, a
    /// pocket, a barn door, a revolving door, a tilt-wash sash, a corner light…) the panels cannot tell, so only their
    /// family's leaves and sashes are checked.
    /// </summary>
    static readonly HashSet<string> Told =
    [
        "D-01", "D-02", "D-03", "D-05", "D-20", "D-21", "D-24", "D-40", "D-41", "D-42", "D-51", "D-60",
        "W-01", "W-02", "W-10", "W-11", "W-12", "W-13", "W-20", "W-21", "W-22", "W-30", "W-31", "W-32", "W-40", "W-41",
        "W-50", "W-51", "W-60", "W-61", "W-70", "W-71", "W-72", "W-73",
    ];

    /// <summary>
    /// What the panels make when the type's own classification says otherwise (forum topic 325): the class the panels make, or
    /// null when the type has none of its own, is an assembly, or its panels make it. A code the panels tell apart is compared
    /// with theirs (glazing alone is no geometry: glazed leaves are still a single or double swing, a sliding leaf); any other,
    /// or a family alone, by its family's leaves and sashes. Nothing is changed: the user picks Apply its geometry or Work it
    /// out from the panels.
    /// </summary>
    public static JoineryClass? Mismatch(JoinerySpec s, bool curtainDoor = false)
    {
        if (s.Classification is not { } c || c.Family == "assembly") return null;
        var d = Derive(s, curtainDoor);
        if (c.Subtype is { } code && Told.Contains(code))
            return d.Subtype == code || Derive(Unglazed(s), curtainDoor).Subtype == code ? null : d;
        if (OperationsOf(s.IsDoor, c.Family) is { } ops && Joinery.Normalised(s).Any(p => !ops.Contains(p.Operation))) return d;
        return null;
    }

    /// <summary>The spec with its door leaves solid: the code its leaves' count and sizes make, glazing aside.</summary>
    static JoinerySpec Unglazed(JoinerySpec s) => s with
    {
        Panels = [.. s.Panels.Select(p => Joinery.IsDoorLeaf(p.Operation) && !Joinery.LiftSlides(p.Operation) ? p with { Glazed = false, Infill = null } : p)],
    };

    /// <summary>
    /// The codes whose geometry is one and plain, so Apply its geometry can build it (forum topic 325): a single or double swing
    /// door, a single-track sliding one, a single or double bi-fold; a single fixed pane, a single or double casement, a single
    /// tilt-and-turn, a single awning or hopper, a two-panel sliding window, a horizontal or vertical centre pivot, a single or
    /// double hung. The others leave a choice (how uneven a leaf-and-a-half is, how many panels slide or fold, what a revolving or
    /// garage door's settings are, where a fixed light goes): they are drawn in Doors and windows (Edit geometry…).
    /// </summary>
    public static readonly string[] GeometryCodes =
        ["D-01", "D-02", "D-20", "D-40", "D-41", "W-01", "W-10", "W-11", "W-12", "W-20", "W-30", "W-40", "W-50", "W-51", "W-60", "W-61"];

    /// <summary>
    /// The type with the panels a code says (forum topic 325, <see cref="GeometryCodes"/>), across the type's width: everything
    /// else kept (size, frame, sash, details, hardware, materials, classification, representations). A door's leaves fill the
    /// bottom row, keeping the first leaf's hand and infill; its rows above (a fanlight) stay, one light across each; sidelights
    /// go. A window's grid is the code's. Refused for a code with no one geometry, another kind's code, a bay or a shaped window,
    /// or panels that would still make another class (frameless glass on pivots).
    /// </summary>
    public static JoinerySpec WithGeometry(JoinerySpec s, string code)
    {
        if (!GeometryCodes.Contains(code)) throw new CommandException($"{code} has no one geometry to apply: draw it in Doors and windows (Edit geometry…).");
        if (code.StartsWith('D') != s.IsDoor) throw new CommandException($"{code} is a {(s.IsDoor ? "window" : "door")}'s code; this is a {(s.IsDoor ? "door" : "window")} type.");
        if (s.Bay != null) throw new CommandException("A bay, bow or box window's faces are its own: edit its geometry.");
        if ((s.Shape?.Kind ?? "rect") != "rect") throw new CommandException("A shaped window keeps its panes: edit its geometry.");
        var panels = Joinery.Normalised(s);
        var first = panels.Where(p => p.Operation != "fixed").OrderBy(p => p.Row).ThenBy(p => p.Col).FirstOrDefault();
        var right = first?.Operation.EndsWith("-right", StringComparison.Ordinal) == true;
        var hand = right ? "right" : "left";
        JoinerySpec o;
        if (s.IsDoor)
        {
            var leaf = panels.Where(p => Joinery.IsDoorLeaf(p.Operation)).OrderBy(p => p.Row).ThenBy(p => p.Col).FirstOrDefault();
            var acting = leaf?.Operation.StartsWith("double-acting", StringComparison.Ordinal) == true ? "double-acting" : "swing";
            JoineryPanel L(int col, string op) => new(col, 0, op, Glazed: leaf?.Glazed ?? false, Infill: leaf?.Infill);
            JoineryPanel[] leaves = code switch
            {
                "D-01" => [L(0, $"{acting}-{hand}")],
                "D-02" => [L(0, $"{acting}-left"), L(1, $"{acting}-right")],
                "D-20" => [L(0, $"door-sliding-{hand}")],
                "D-40" => [L(0, $"folding-{hand}")],
                _ => [L(0, "folding-left"), L(1, "folding-right")],
            };
            var cols = leaves.Length;
            // A fanlight over the leaves (rows above with no leaf in them, none reaching down) stays, one light across each row.
            var keepRows = s.Rows.Length > 1 && panels.All(p => p.Row == 0 ? p.RowSpan == 1 : !Joinery.IsDoorLeaf(p.Operation));
            var upper = keepRows
                ? Enumerable.Range(1, s.Rows.Length - 1).Select(r => panels.Where(p => p.Row == r).OrderBy(p => p.Col).First() is var top
                    ? new JoineryPanel(0, r, top.Operation, cols, top.RowSpan, top.Glazed, top.Infill) : null).OfType<JoineryPanel>()
                    .Where(p => p.Row + p.RowSpan <= s.Rows.Length).ToArray()
                : [];
            o = s with
            {
                Columns = [.. Enumerable.Repeat(1.0, cols)], Rows = keepRows ? s.Rows : [1], Transoms = keepRows ? s.Transoms : null,
                Panels = [.. leaves, .. upper], Mullions = cols > 1 ? [0] : null,
                Meeting = code == "D-02" ? s.Meeting ?? new JoineryMeeting() : s.Meeting,
            };
        }
        else
        {
            (double[] Cols, double[] Rows, JoineryPanel[] Panels) g = code switch
            {
                "W-01" => ([1], [1], [new(0, 0, "fixed")]),
                "W-10" => ([1], [1], [new(0, 0, $"side-{hand}")]),
                "W-11" => ([1, 1], [1], [new(0, 0, "side-left"), new(1, 0, "side-right")]),
                "W-12" => ([1], [1], [new(0, 0, $"tilt-turn-{hand}")]),
                "W-20" => ([1], [1], [new(0, 0, "top-hung")]),
                "W-30" => ([1], [1], [new(0, 0, "bottom-hung")]),
                // Two sashes on their tracks, each sliding over the other.
                "W-40" => ([1, 1], [1], [new(0, 0, "sliding-right"), new(1, 0, "sliding-left")]),
                "W-50" => ([1], [1], [new(0, 0, "pivot-horizontal")]),
                "W-51" => ([1], [1], [new(0, 0, "pivot-vertical")]),
                // The bottom sash slides up; a single hung's top one is fixed.
                "W-60" => ([1], [1, 1], [new(0, 0, "sliding-vertical"), new(0, 1, "fixed")]),
                _ => ([1], [1, 1], [new(0, 0, "sliding-vertical"), new(0, 1, "sliding-vertical")]),
            };
            o = s with { Columns = g.Cols, Rows = g.Rows, Panels = g.Panels, Mullions = null, Transoms = null };
        }
        var made = Derive(o);
        if (made.Subtype != code && Derive(Unglazed(o)).Subtype != code)
            throw new CommandException($"These panels would still make {made.Subtype} ({made.Family}): edit its geometry.");
        return o;
    }

    /// <summary>
    /// The panel operations a family's configurator offers (decision 943: what does not apply is not shown): a door's leaves of
    /// its family, with the fixed panes and sashes a door's sidelights and transom lights take; a window's sashes of its
    /// family. Null: every one (a specialty type, an assembly).
    /// </summary>
    public static string[]? OperationsOf(bool door, string family)
    {
        var f = FamilyOf(door, family);
        if (f?.Operations is not { } own) return null;
        return door ? [.. own, .. Joinery.WindowOperations] : own;
    }

    // ── Representations ─────────────────────────────────────────────────

    /// <summary>The levels of development a representation is chosen for (300 stands for 350 and 400: a plan draws one symbol from 300 up).</summary>
    public static readonly int[] Lods = [PlanDetail.Lod100, PlanDetail.Lod200, PlanDetail.Lod300];

    public static readonly string[] ModelSources = ["builtin", "box"];

    /// <summary>A plan detail level's LOD (Coarse 100, Medium 200, Fine 300).</summary>
    public static int LodOfLevel(int level) => level <= PlanDetail.Coarse ? PlanDetail.Lod100 : level == PlanDetail.Medium ? PlanDetail.Lod200 : PlanDetail.Lod300;

    /// <summary>The plan symbol a type draws at a plan detail level: the one naming its LOD, else null (Lapin's).</summary>
    public static JoineryPlanSymbol? PlanFor(JoinerySpec s, int level)
    {
        var lod = LodOfLevel(level);
        return s.Representations?.Plan?.FirstOrDefault(p => p.Lods?.Contains(lod) == true);
    }

    /// <summary>The 3D model a type stands for at a LOD: the one naming it (300 for 350 and 400), else null (Lapin's body).</summary>
    public static JoineryModel? ModelFor(JoinerySpec s, int lod)
    {
        var l = lod >= PlanDetail.Lod300 ? PlanDetail.Lod300 : lod >= PlanDetail.Lod200 ? PlanDetail.Lod200 : PlanDetail.Lod100;
        return s.Representations?.Models?.FirstOrDefault(p => p.Lods?.Contains(l) == true);
    }

    /// <summary>A type's representations as a command gives them, checked: names given and unique, symbols of the project's, each LOD named once.</summary>
    public static JoineryRepresentations? ReadRepresentations(IModelView m, JsonNode? n)
    {
        if (n is null) return null;
        if (n is not JsonObject o) throw new CommandException("Representations are {plan: [...], models: [...]}.");
        static int[]? LodList(JsonNode? x)
        {
            if (x is null) return null;
            var list = x is JsonArray arr ? arr.Select(v => PlanDetail.LodOf(v) ?? throw new CommandException(PlanDetail.LodProblem)).ToArray() : throw new CommandException("Lods are a list: 100, 200, 300.");
            if (list.Any(l => !Lods.Contains(l))) throw new CommandException("A symbol or a model is chosen for LOD 100, 200 or 300 (300 stands for 350 and 400 too).");
            return [.. list.Distinct().Order()];
        }
        static string NameOf(JsonNode? x) => ((string?)x?["name"])?.Trim() is { Length: > 0 } name ? name : throw new CommandException("Each representation has a name.");
        var plan = (o["plan"] as JsonArray)?.OfType<JsonObject>().Select(x =>
        {
            var symbol = ((string?)x["symbol"])?.Trim() is { Length: > 0 } id ? id : null;
            if (symbol != null && Symbols.DefOf(m, symbol) == null) throw new CommandException($"There is no symbol „{symbol}”.");
            return new JoineryPlanSymbol(NameOf(x), symbol, LodList(x["lods"]), x["fit"] is JsonValue fv && fv.TryGetValue<bool>(out var fit) && fit);
        }).ToArray();
        var models = (o["models"] as JsonArray)?.OfType<JsonObject>().Select(x =>
        {
            var source = ((string?)x["source"])?.Trim() ?? "builtin";
            if (!ModelSources.Contains(source)) throw new CommandException("A 3D model is builtin or box.");
            return new JoineryModel(NameOf(x), source, LodList(x["lods"]));
        }).ToArray();
        void Check(IEnumerable<(string Name, int[]? Lods)> list, string what)
        {
            var items = list.ToList();
            if (items.GroupBy(i => i.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new CommandException($"„{twice.Key}” names two {what}.");
            if (items.SelectMany(i => i.Lods ?? []).GroupBy(l => l).FirstOrDefault(g => g.Count() > 1) is { } lod) throw new CommandException($"LOD {lod.Key} is given to two {what}.");
        }
        Check(plan?.Select(p => (p.Name, p.Lods)) ?? [], "plan symbols");
        Check(models?.Select(p => (p.Name, p.Lods)) ?? [], "3D models");
        if ((plan == null || plan.Length == 0) && (models == null || models.Length == 0)) return null;
        return new JoineryRepresentations(plan is { Length: > 0 } ? plan : null, models is { Length: > 0 } ? models : null);
    }

    /// <summary>
    /// A user's plan symbol in the type frame (X along the wall about the opening's middle, Y across, + to the exterior), at its
    /// size or stretched along to the opening (<see cref="JoineryPlanSymbol.Fit"/>); the symbol's +Y is the side the leaves
    /// open to, the type frame's −Y. Null when the symbol is gone.
    /// </summary>
    public static List<JStroke>? SymbolStrokes(IModelView m, JoinerySpec s, JoineryPlanSymbol rep)
    {
        if (rep.Symbol is not { } id || Symbols.DefOf(m, id) is not { } def) return null;
        var sd = SymbolRender.Render(m, def, Symbols.Resolver(m, def, null, null), 0.001);
        var loops = sd.Strokes.Select(st => (st.Pts.Select(p => new Vec2(p.X * 0.001, p.Y * 0.001)).ToList(), st.Closed))
            .Concat(sd.Fills.SelectMany(f => f.Loops).Select(l => (l.Select(p => new Vec2(p.X * 0.001, p.Y * 0.001)).ToList(), true))).ToList();
        var k = 1.0;
        if (rep.Fit && loops.SelectMany(l => l.Item1).ToList() is { Count: > 0 } all)
        {
            var span = all.Max(p => Math.Abs(p.X)) * 2;
            if (span > 1e-6) k = s.Width / span;
        }
        return [.. loops.Where(l => l.Item1.Count >= 2).Select(l => new JStroke([.. l.Item1.Select(p => new Vec2(p.X * k, -p.Y))], "outline", l.Item2))];
    }

    /// <summary>A type's plan at a detail level as the representations choose it: the user's symbol when one names its LOD, else the symbol engine's.</summary>
    public static (List<JStroke> Strokes, JoineryPlanSymbol? Chosen) PlanAt(IModelView m, JoinerySpec s, int level, Func<List<JStroke>> builtin)
    {
        if (PlanFor(s, level) is { Symbol: not null } rep && SymbolStrokes(m, s, rep) is { } own) return (own, rep);
        return (builtin(), PlanFor(s, level));
    }

    // ── The catalogue for the interface ─────────────────────────────────

    public static JsonObject Catalogue() => new()
    {
        ["categories"] = new JsonArray([.. Categories.Select(c => (JsonNode)c)]),
        ["operationModes"] = new JsonArray([.. OperationModes.Select(c => (JsonNode)c)]),
        ["lods"] = new JsonArray([.. Lods.Select(l => (JsonNode)l)]),
        ["modelSources"] = new JsonArray([.. ModelSources.Select(l => (JsonNode)l)]),
        ["door"] = KindJson(true),
        ["window"] = KindJson(false),
    };

    static JsonObject KindJson(bool door) => new()
    {
        ["categories"] = new JsonArray([.. CategoriesOf(door).Select(c => (JsonNode)new JsonObject { ["key"] = c, ["families"] = new JsonArray([.. FamiliesIn(c, door).Select(f => (JsonNode)f.Key)]) })]),
        ["properties"] = new JsonArray([.. (door ? DoorProperties : WindowProperties).Select(p => (JsonNode)p)]),
        ["families"] = new JsonArray([.. FamiliesOf(door).Select(f => (JsonNode)new JsonObject
        {
            ["key"] = f.Key, ["label"] = f.Label,
            ["subtypes"] = new JsonArray([.. f.Subtypes.Select(st => (JsonNode)new JsonObject { ["code"] = st.Code, ["label"] = st.Label, ["geometry"] = GeometryCodes.Contains(st.Code) })]),
            ["applies"] = new JsonObject([.. (door ? DoorProperties : WindowProperties).Select((p, i) => new KeyValuePair<string, JsonNode?>(p, f.Applies[i]))]),
            ["operations"] = OperationsOf(door, f.Key) is { } ops ? new JsonArray([.. ops.Select(o => (JsonNode)o)]) : null,
        })]),
    };

    public static JsonObject ToJson(JoineryClass c) => new() { ["category"] = c.Category, ["family"] = c.Family, ["subtype"] = c.Subtype, ["operationMode"] = c.OperationMode };

    /// <summary>A type's mismatch for the type manager (forum topic 325): {derived, chosen}, or null when its panels make what it says.</summary>
    public static JsonObject? MismatchJson(JoinerySpec s, bool curtainDoor = false) =>
        Mismatch(s, curtainDoor) is { } d ? new JsonObject { ["derived"] = ToJson(d), ["chosen"] = ToJson(s.Classification!) } : null;
}
