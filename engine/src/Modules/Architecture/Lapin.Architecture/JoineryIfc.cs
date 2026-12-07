using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Doors and windows in IFC's terms, both ways (docs/spec-ifc.md, "Deschiderea
/// ușilor și ferestrelor").
/// <para>
/// The rule: a door's or window's local +Y is the way its panels open, and left
/// and right are as seen looking that way (IFC's IfcDoorTypeOperationEnum; a
/// window's "as seen from outside" is the same thing for one opening inwards).
/// The configurator's names already are that: a type's panels open to the
/// interior (−Y of the type frame), and "swing-left" has its hinges on the left
/// of someone pushing it open. An element flipped on one axis (hand or side)
/// is its type's mirror image; flipped on both, it is the type turned round.
/// </para>
/// </summary>
public sealed class JoineryIfc : IJoineryIfc
{
    public IfcJoineryType? Type(IModelView m, Entity type, bool mirrored) =>
        JoinerySpec.From(type.Attrs["spec"]) is { } spec ? Of(spec, mirrored) : null;

    public static IfcJoineryType Of(JoinerySpec spec, bool mirrored = false)
    {
        string M(string v) => mirrored ? IfcHands.Mirror(v) : v;
        var (op, user) = spec.IsDoor ? Joinery.DoorOperation(spec) : Joinery.WindowPartitioning(spec);
        // A bay, bow or box window's panels and lining are its faces unfolded side by side (report #60).
        if (BayWindows.Projecting(spec)) spec = BayWindows.Developed(spec);
        // A door panel's width is a ratio of the clear opening's (inside the lining).
        var inner = Joinery.InnerRect(spec);
        var clear = Math.Max(1e-9, inner.X1 - inner.X0);
        // Every panel (forum topic 34: a door's transom lights and sashes too, each with its own operation).
        var ordered = Joinery.Normalised(spec).OrderBy(p => p.Row).ThenBy(p => p.Col).ToList();
        var panels = ordered
            .Select(p =>
            {
                var r = Joinery.PanelRect(spec, p);
                return spec.IsDoor
                    ? new IfcJoineryPanel(Joinery.DoorPanelOperation(p.Operation), M(Joinery.PanelPosition(spec, p, "door")), Math.Round(Math.Min(1, (r.X1 - r.X0) / clear), 4))
                    : new IfcJoineryPanel(M(Joinery.WindowPanelOperation(p.Operation)), M(Joinery.PanelPosition(spec, p, "window")));
            }).ToList();
        // What IFC's terms lose, in Lapin_Joinery on the type: a door's panels' own operations (a sash's in
        // IfcWindowPanelOperationEnum's terms, a lift-and-slide leaf's LIFTANDSLIDE), in the panels' order; the glazing's build-up.
        var props = new List<(string Name, string Value)>();
        if (spec.IsDoor && ordered.Any(p => Joinery.IsSash(p.Operation) || Joinery.LiftSlides(p.Operation)))
            props.Add(("PanelOperations", string.Join("; ", ordered.Select(p => M(Joinery.DoorPanelTerm(p.Operation))))));
        if (ordered.FirstOrDefault(p => Joinery.LiftSlides(p.Operation)) is { } hs) props.Add(("Opening", hs.Operation.StartsWith("lift", StringComparison.Ordinal) ? "lift-and-slide" : "tilt-and-slide"));
        if (spec.Sash.Glazing is { Length: > 0 } glazing && spec.Frameless == null) props.Add(("Glazing", glazing));
        // A louvred window (forum topic 408, decision 1569): IFC has no louvre operation (OTHEROPERATION on its panels), so each panel's
        // own term (LOUVRE, LOUVREFIXED) and the blades' settings, read back by Lapin.
        if (!spec.IsDoor && ordered.Any(p => LouvreBanks.Is(p.Operation)))
            props.Add(("PanelOperations", string.Join("; ", ordered.Select(p => LouvreBanks.Is(p.Operation) ? LouvreBanks.Term(p.Operation) : M(Joinery.WindowPanelOperation(p.Operation))))));
        if (ordered.Any(p => LouvreBanks.Is(p.Operation))) props.AddRange(LouvreBanks.Properties(spec).Select(x => x.Name == "LouvreOperator" ? (x.Name, mirrored ? IfcHands.MirrorText("-" + x.Value)[1..] : x.Value) : x));
        // The type's own classification (decision 943), written only when it has one, so a type without exports as before.
        if (spec.Classification is { } cls)
        {
            props.Add(("Category", cls.Category));
            props.Add(("Family", cls.Family));
            if (cls.Subtype != null) props.Add(("ClassificationCode", cls.Subtype));
            if (cls.OperationMode != null) props.Add(("OperationMode", cls.OperationMode));
            // What IFC names and the panels cannot say: a revolving door (D-50), an overhead door (D-51) not drawn as a garage door.
            if (spec.IsDoor && cls.Subtype == "D-50") (op, user) = ("REVOLVING", null);
            else if (spec.IsDoor && cls.Subtype == "D-51" && GarageDoors.KindOf(spec) == null) (op, user) = ("ROLLINGUP", null);
        }
        var (mullions, transoms) = Joinery.LiningOffsets(spec);
        if (mirrored) mullions = mullions.Select(x => Math.Round(1 - x, 6)).Reverse().ToList();
        // IFC has one mullion and one transom thickness: the widest there is (decision 466).
        var (mw, tw) = Joinery.LiningBars(spec);
        // Frameless glass has no lining (tester's question 7): its thickness is the glass's, its width none, the gaps part the panes.
        var lining = spec.Frameless is { } fl
            ? new IfcJoineryLining(fl.Glass, 0, fl.Gap, fl.Gap, 0, mullions, transoms)
            : new IfcJoineryLining(spec.Frame.Depth, spec.FrameFace, mw, tw, spec.IsDoor ? Math.Max(0, spec.Threshold) : 0, mullions, transoms);
        // A garage door (topic #48, decision 530): IFC4X3 names a lifting door, IFC4 only a rolling one; its user-defined text in capitals.
        var garage = GarageDoors.KindOf(spec) is { } g ? GarageDoors.Operation(g).Ifc4X3 : null;
        string? Text(string u) => !mirrored ? u : u.Any(char.IsLower) ? IfcHands.MirrorText(u) : IfcHands.Mirror(u);
        return new IfcJoineryType(spec.IsDoor, M(op), user is { } u ? Text(u) : null, panels, lining)
        {
            Operation4X3 = garage is { } g43 ? M(g43) : null,
            Properties = props.Count > 0 ? props : null,
        };
    }

    /// <summary>
    /// A curtain wall's door at the size it stands in its cell (report #133), or a door or window of its own size (forum topic
    /// 140): IFC's OverallWidth and OverallHeight are the occurrence's; null for one of its type's size.
    /// </summary>
    public (double Width, double Height)? Size(IModelView m, Entity element) =>
        CurtainCells.SeatOf(m, element) is { Spec: { } s } ? (s.Width, s.Height)
        : Openings.HasOwnSize(element) && Openings.SpecOf(m, element.Id) is { } own ? (own.Width, own.Height) : null;

    public IfcJoineryPlace? Place(IModelView m, Entity element)
    {
        var opening = Openings.OpeningOf(m, element.Id);
        var wall = opening == null ? null : Openings.WallOf(m, opening.Id);
        // A curtain wall's door: in its cell's frame (report #133).
        if (opening == null && CurtainCells.SeatOf(m, element) is { Problem: null } seat) return PlaceIn(element, seat.Frame, seat.Placed);
        if (opening == null || wall == null) return null;
        var p = Openings.Place(m, opening);
        var f = Openings.FrameOf(m, wall, p.Along);
        return PlaceIn(element, f, p);
    }

    static IfcJoineryPlace PlaceIn(Entity element, Openings.WallFrame f, Openings.Placed p)
    {
        var sx = element.Bool("flipHand") ? -1 : 1;
        var sy = element.Bool("flipSide") ? -1 : 1;
        // The type frame's −Y (the interior, where the panels open) is the wall's left; a flipped side opens the other way.
        var y = f.Left * sy;
        var x = new Vec2(y.Y, -y.X);
        var face = sy > 0 ? f.YMin : f.YMax;
        var mid = f.At(p.Along, face, p.FillSill);
        // The fill's own width: its opening may be the file's, larger (Openings.HoleWidthKey).
        var origin = mid - new Vec3(x.X, x.Y, 0) * ((p.Spec?.Width ?? p.Width) / 2);
        return new IfcJoineryPlace(origin, new Vec3(x.X, x.Y, 0), new Vec3(y.X, y.Y, 0), sx * sy < 0);
    }

    // ─── From IFC ───────────────────────────────────────────────────────────

    static string? Lapin(string ifc) => ifc switch
    {
        "FIXEDCASEMENT" => "fixed",
        "SIDEHUNGLEFTHAND" => "side-left",
        "SIDEHUNGRIGHTHAND" => "side-right",
        "TILTANDTURNLEFTHAND" => "tilt-turn-left",
        "TILTANDTURNRIGHTHAND" => "tilt-turn-right",
        "BOTTOMHUNG" => "bottom-hung",
        "TOPHUNG" => "top-hung",
        "PIVOTHORIZONTAL" => "pivot-horizontal",
        "PIVOTVERTICAL" => "pivot-vertical",
        "SLIDINGVERTICAL" => "sliding-vertical",
        // Lapin's own terms for a louvre bank (forum topic 408), from Lapin_Joinery's PanelOperations.
        _ => LouvreBanks.FromTerm(ifc),
    };

    /// <summary>The door leaves an OperationType names, left to right; null when it names none Lapin draws.</summary>
    static string[]? Leaves(string op) => op switch
    {
        "SINGLE_SWING_LEFT" => ["swing-left"],
        "SINGLE_SWING_RIGHT" => ["swing-right"],
        "DOUBLE_SWING_LEFT" => ["double-acting-left"],
        "DOUBLE_SWING_RIGHT" => ["double-acting-right"],
        "SLIDING_TO_LEFT" => ["door-sliding-left"],
        "SLIDING_TO_RIGHT" => ["door-sliding-right"],
        "FOLDING_TO_LEFT" => ["folding-left"],
        "FOLDING_TO_RIGHT" => ["folding-right"],
        "SWING_FIXED_LEFT" => ["swing-left", "fixed"],
        "SWING_FIXED_RIGHT" => ["fixed", "swing-right"],
        "DOUBLE_DOOR_SINGLE_SWING" => ["swing-left", "swing-right"],
        "DOUBLE_DOOR_SINGLE_SWING_OPPOSITE_LEFT" => ["swing-left", "swing-left"],
        "DOUBLE_DOOR_SINGLE_SWING_OPPOSITE_RIGHT" => ["swing-right", "swing-right"],
        "DOUBLE_DOOR_DOUBLE_SWING" => ["double-acting-left", "double-acting-right"],
        "DOUBLE_DOOR_SLIDING" => ["door-sliding-left", "door-sliding-right"],
        "DOUBLE_DOOR_FOLDING" => ["folding-left", "folding-right"],
        _ => null,
    };

    static int Order(string position) => position switch { "LEFT" => 0, "RIGHT" => 2, _ => 1 };

    /// <summary>
    /// A type's panels from what an IFC file says of it: a door's OperationType (or
    /// its user-defined text when it is Lapin's own, or its panels' properties), a
    /// window's PartitioningType with its panels' operations by position. What the
    /// file does not say keeps <paramref name="baseSpec"/>'s; null when it says
    /// nothing Lapin can use.
    /// </summary>
    public static JoinerySpec? FromIfc(JoinerySpec baseSpec, string? operation, string? userDefined, IReadOnlyList<IfcJoineryPanel>? panels)
    {
        operation = operation is "NOTDEFINED" or "" ? null : operation;
        panels ??= [];
        return baseSpec.IsDoor ? Door(baseSpec, operation, userDefined, panels) : Window(baseSpec, operation, panels);
    }

    static JoinerySpec? Door(JoinerySpec s, string? operation, string? userDefined, IReadOnlyList<IfcJoineryPanel> panels)
    {
        // A garage door (topic #48, decision 530): ROLLINGUP, IFC4X3's LIFTING_HORIZONTAL, or Lapin's user-defined names (and a
        // file's whose only panel rolls up); one panel filling the opening, the rest of its settings the defaults.
        var garage = GarageDoors.FromIfc(operation, userDefined)
            ?? (operation is null or "USERDEFINED" && panels.Count == 1 && panels[0].Operation == "ROLLINGUP" ? "roller" : null);
        if (garage != null) return s with { Columns = [1], Rows = [1], Panels = [new JoineryPanel(0, 0, garage)], Mullions = null, Meeting = null, Threshold = 0 };
        string[]? leaves = operation == null ? null : Leaves(operation);
        double[]? widths = null;
        if (leaves == null && userDefined is { Length: > 0 } text)
        {
            // Lapin's own user-defined text: its operations, left to right.
            var ops = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            // A window's sashes beside the leaves too (forum topic 34).
            if (ops.Length > 0 && ops.All(o => o == "fixed" || Joinery.IsDoorLeaf(o) || Joinery.IsSash(o))) leaves = ops;
        }
        if (panels.Count > 0)
        {
            var ordered = panels.OrderBy(p => Order(p.Position)).ToList();
            // The way a sliding door runs, when its operation says it.
            var hand = operation is "SLIDING_TO_LEFT" ? "left" : operation is "SLIDING_TO_RIGHT" ? "right" : null;
            string Of(IfcJoineryPanel p) => p.Operation switch
            {
                "SWINGING" => p.Position == "RIGHT" ? "swing-right" : "swing-left",
                "DOUBLE_ACTING" => p.Position == "RIGHT" ? "double-acting-right" : "double-acting-left",
                "SLIDING" => p.Position == "RIGHT" ? "door-sliding-right" : "door-sliding-left",
                "FOLDING" => p.Position == "RIGHT" ? "folding-right" : "folding-left",
                // Lapin's own terms (forum topic 34): a lift-and-slide leaf slides away from its side's fixed pane, a sash is its window operation.
                "LIFTANDSLIDE" => "lift-slide-" + (hand ?? (p.Position == "LEFT" ? "right" : "left")),
                "TILTANDSLIDE" => "tilt-slide-" + (hand ?? (p.Position == "LEFT" ? "right" : "left")),
                "SLIDINGHORIZONTAL" => p.Position == "RIGHT" ? "sliding-right" : "sliding-left",
                var w when Lapin(w) is { } sash => sash,
                _ => "fixed",
            };
            // The file's panels say more than its operation when they carry Lapin's own terms (one row, as many as the leaves named).
            var own = ordered.Any(p => p.Operation is "LIFTANDSLIDE" or "TILTANDSLIDE" || Lapin(p.Operation) is { } x && x != "fixed");
            if (leaves == null || own && (leaves.Length == ordered.Count || leaves.Length == 1 && ordered.Count == 2)) leaves = [.. ordered.Select(Of)];
            if (ordered.Count == leaves.Length && ordered.All(p => p.Width is > 0 and <= 1)) widths = [.. ordered.Select(p => p.Width!.Value)];
        }
        if (leaves == null || leaves.Length == 0) return null;
        widths ??= leaves.Length == 2 && leaves.Contains("fixed") ? leaves.Select(l => l == "fixed" ? 1.0 : 2.0).ToArray() : leaves.Select(_ => 1.0).ToArray();
        return s with { Columns = widths, Rows = [1], Panels = [.. leaves.Select((op, i) => new JoineryPanel(i, 0, op))], Mullions = LeafMullions(leaves), Meeting = null };
    }

    /// <summary>
    /// The mullions between a file's door leaves (in-app report #214, decision 1089): none where two leaves meet. IFC's door has no
    /// mullion (IfcDoorLiningProperties has none, unlike a window's lining), so a pair of doors (DOUBLE_DOOR_SINGLE_SWING…, or two
    /// panels side by side) is two leaves meeting, butt: the left one hinged (or running, folding) to its left, the right one to its
    /// right, their free edges together. A leaf beside a fixed pane or a sash, or two hinged on the same side (an opposite swing,
    /// one hung on the middle), keeps the frame's mullion. Null when no two leaves meet (every boundary the frame's, as before).
    /// </summary>
    static double?[]? LeafMullions(string[] leaves)
    {
        static bool ToLeft(string op) => op is "swing-left" or "double-acting-left" or "door-sliding-left" or "folding-left";
        static bool ToRight(string op) => op is "swing-right" or "double-acting-right" or "door-sliding-right" or "folding-right";
        var bars = Enumerable.Range(0, Math.Max(0, leaves.Length - 1)).Select(i => ToLeft(leaves[i]) && ToRight(leaves[i + 1]) ? 0.0 : (double?)null).ToArray();
        return bars.Any(b => b == 0) ? bars : null;
    }

    static JoinerySpec? Window(JoinerySpec s, string? partitioning, IReadOnlyList<IfcJoineryPanel> panels)
    {
        (double[] Cols, double[] Rows, List<JoineryPanel> Cells)? grid = partitioning switch
        {
            "SINGLE_PANEL" => ([1], [1], [new(0, 0, "")]),
            "DOUBLE_PANEL_VERTICAL" => ([1, 1], [1], [new(0, 0, ""), new(1, 0, "")]),
            "TRIPLE_PANEL_VERTICAL" => ([1, 1, 1], [1], [new(0, 0, ""), new(1, 0, ""), new(2, 0, "")]),
            "DOUBLE_PANEL_HORIZONTAL" => ([1], [1, 1], [new(0, 0, ""), new(0, 1, "")]),
            "TRIPLE_PANEL_HORIZONTAL" => ([1], [1, 1, 1], [new(0, 0, ""), new(0, 1, ""), new(0, 2, "")]),
            "TRIPLE_PANEL_BOTTOM" => ([1, 1], [1, 1], [new(0, 0, "", ColSpan: 2), new(0, 1, ""), new(1, 1, "")]),
            "TRIPLE_PANEL_TOP" => ([1, 1], [1, 1], [new(0, 0, ""), new(1, 0, ""), new(0, 1, "", ColSpan: 2)]),
            "TRIPLE_PANEL_LEFT" => ([1, 1], [1, 1], [new(0, 0, "", RowSpan: 2), new(1, 0, ""), new(1, 1, "")]),
            "TRIPLE_PANEL_RIGHT" => ([1, 1], [1, 1], [new(0, 0, ""), new(0, 1, ""), new(1, 0, "", RowSpan: 2)]),
            _ => null,
        };
        if (grid == null)
        {
            // No partitioning Lapin knows: the panels side by side, as the file lists them by position.
            if (panels.Count is 0 or > 6) return null;
            var n = panels.Count;
            grid = ([.. Enumerable.Repeat(1.0, n)], [1], [.. Enumerable.Range(0, n).Select(i => new JoineryPanel(i, 0, ""))]);
        }
        var (cols, rows, cells) = grid.Value;
        string Default(JoineryPanel c) =>
            cells.Count == 1 ? "tilt-turn-left"
            : cols.Length > 1 && c.Col == 0 && c.Row == 0 ? "tilt-turn-left"
            : cols.Length > 1 && c.Col + c.ColSpan == cols.Length && c.Row == 0 && cells.Count(x => x.Row == 0) > 1 ? "side-right"
            : rows.Length > 1 && cols.Length == 1 && c.Row == 0 ? "tilt-turn-left"
            : "fixed";
        // Each panel the file describes goes to the cell at its position; the rest keep Lapin's default.
        var ops = cells.Select(Default).ToArray();
        var left = panels.ToList();
        IfcJoineryPanel? Take(Func<IfcJoineryPanel, bool> where) { var p = left.FirstOrDefault(where); if (p != null) left.Remove(p); return p; }
        for (var i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            var position = cells.Count == 1 ? null
                : cols.Length > 1 && rows.Length == 1 ? (c.Col == 0 ? "LEFT" : c.Col + c.ColSpan == cols.Length ? "RIGHT" : "MIDDLE")
                : cols.Length == 1 ? (c.Row == 0 ? "BOTTOM" : c.Row + c.RowSpan == rows.Length ? "TOP" : "MIDDLE")
                : c.ColSpan == cols.Length ? (c.Row == 0 ? "BOTTOM" : "TOP")
                : c.RowSpan == rows.Length ? (c.Col == 0 ? "LEFT" : "RIGHT")
                : c.Col == 0 ? "LEFT" : "RIGHT";
            // Lapin itself calls a panel across the whole width (or height) MIDDLE.
            var spans = cells.Count > 1 && (c.ColSpan == cols.Length && cols.Length > 1 || c.RowSpan == rows.Length && rows.Length > 1);
            var p = position == null ? Take(_ => true) : Take(x => x.Position == position) ?? (spans ? Take(x => x.Position == "MIDDLE") : null);
            if (p != null && Lapin(p.Operation) is { } op) ops[i] = op;
            else if (p is { Operation: "SLIDINGHORIZONTAL" }) ops[i] = position == "RIGHT" ? "sliding-right" : "sliding-left";
        }
        return s with { Columns = cols, Rows = rows, Panels = [.. cells.Select((c, i) => c with { Operation = ops[i] })] };
    }
}
