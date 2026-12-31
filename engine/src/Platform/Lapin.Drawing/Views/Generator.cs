using Lapin.Geometry;

namespace Lapin.Drawing.Views;

/// <summary>
/// A solid to draw: its element, IFC class, part key and material (an IfcMaterial id). <see cref="CutInPlan"/>: a part of a
/// class plans draw by its symbol (<see cref="Generator.SymbolicInPlan"/>) that has none (a door from an IFC file), cut as any other.
/// </summary>
public sealed record DrawPart(Solid Solid, string Element, string Class, string? Key = null, string? Material = null, bool CutInPlan = false)
{
    /// <summary>A part an elevation or a section draws by its element's silhouettes (<see cref="Silhouette"/>) instead of its edges: it still sizes the view, never drawn.</summary>
    public bool BySilhouette { get; init; }
    /// <summary>
    /// A curve made of flats (a member's fillets at LOD 400): no line between two flats that both face the eye and turn gently, as the
    /// 3D's edges (<see cref="Tessellator.CreaseDeg"/>), whatever drew the fold. Every other part is drawn so only on the seams between a
    /// curve's chords (<see cref="HiddenLines.ChordSeams"/>): a curved wall, an arch, a barrel roof or a round column shows its outline
    /// and real edges, a low ridge or a slab's fall keeps its line.
    /// </summary>
    public bool Smooth { get; init; }
    /// <summary>
    /// A part drawn only where it is seen, never by its hidden lines: a roof a plan looks down on (forum topic 367, decision 1100),
    /// whose covering's underside and the layers under it would otherwise draw dashed under every slope.
    /// </summary>
    public bool NoHidden { get; init; }
    /// <summary>
    /// A part of an element a plan draws by its symbol that still hides what lies under it there (a window's sill over the parapet,
    /// decision 1640): the bodies' lines seen in its footprint (in its cut, where the plan cuts it) are not drawn (<see cref="Generator"/>'s Covered).
    /// </summary>
    public bool Covers { get; init; }
    /// <summary>
    /// A section or an elevation draws its cut only as a band this deep (m) under its top: the ground's line and the earth under it
    /// (a terrain's body, <c>GeometryPart.CutBand</c>), the band's bottom without a line. Null: its cut whole. Plans ignore it.
    /// </summary>
    public double? CutBand { get; init; }
    /// <summary>
    /// How a plan draws the part when it lies wholly above its cut (forum topic 549, a wall's lintel over an opening): null as any
    /// overhead part (dashed); <c>none</c> not at all; <c>open</c> only outside the plan's cut areas (within the opening, not over
    /// the walls it bears on). Sections, elevations and the parts a plan cuts or sees below its cut are not touched.
    /// </summary>
    public string? OverheadInPlan { get; init; }
}

/// <summary>One stroke of a silhouette, in its own (across, up) metres from the figure's foot: a closed contour or an open line.</summary>
public sealed record SilhouetteStroke(IReadOnlyList<Vec2> Points, bool Closed = true);

/// <summary>
/// A figure as an elevation or a section draws it (decision 341): a flat outline standing at <see cref="At"/> (its foot),
/// not its body's edges. <see cref="Facing"/>: always turned to the viewer (a person, a tree: <see cref="Side"/> alone); else
/// <see cref="Side"/> (along <see cref="Axis"/>, a car's length) when the view sees it more from the side, <see cref="Front"/>
/// (across) otherwise, mirrored as it faces. <see cref="Mode"/>: the entourage mode it belongs to (outline, abstract).
/// </summary>
public sealed record Silhouette(Vec3 At, IReadOnlyList<SilhouetteStroke> Side, IReadOnlyList<SilhouetteStroke>? Front = null, Vec2? Axis = null, string? Mode = null)
{
    public bool Facing => Front == null || Axis == null;
}

/// <summary>A silhouette to draw for an element: its fill (a colour, or none), its lines' own style (a thin pen).</summary>
public sealed record DrawSilhouette(Silhouette Shape, string Element, string Class, string? Fill = null, LineStyleSpec? Own = null);

/// <summary>A line an element draws in plan by itself (a door's swing, a roof's ridge): its role (projection, overhead…), and the style its file gave it.</summary>
public sealed record DrawSymbol(IReadOnlyList<Vec2> Points, bool Closed, string Element, string Class, string Role, LineStyleSpec? Own = null)
{
    /// <summary>A line in space (a steel member's axis at LOD 100, decision 405): drawn in every kind of view, mapped by its frame, where it lies within its depth.</summary>
    public IReadOnlyList<Vec3>? Points3 { get; init; }

    /// <summary>
    /// The top (world height) of an element a plan's range holds under its own level (forum topic 367, post 5): its symbol is
    /// drawn only where nothing the plan sees lies over it higher up (a floor between, the lintel over a door), as its body
    /// would be hidden there. Null: drawn whole, as an element of the plan's own storey is.
    /// </summary>
    public double? Under { get; init; }
}

/// <summary>
/// A drawn line: its role (cut, projection, hidden, overhead, beyond), its element and class, a style a line edit gave it,
/// and the style the element's own 2D gave it (an IFC file's colour and pattern), under every other.
/// </summary>
public sealed record DLine(Vec2 A, Vec2 B, string Role, string Element, string Class, LineStyleSpec? Style = null, LineStyleSpec? Own = null);

/// <summary>An area an element's own 2D fills (an IFC annotation fill area): even-odd loops, its colour.</summary>
public sealed record DFill(IReadOnlyList<Vec2[]> Loops, string Element, string Class, string? Color);

/// <summary>A text of an element's own 2D: where (view m), its height (m on the model; null: the drawing's default), angle (°), colour.</summary>
public sealed record DText(Vec2 At, string Text, double? Height, double Angle, string Element, string Class, string? Color);

/// <summary>What a cut takes out of one part: closed loops, even-odd, with the part's material.</summary>
public sealed record DPolygon(IReadOnlyList<Vec2[]> Loops, string Element, string Class, string? Key, string? Material);

/// <summary>
/// A view's drawing in its own coordinates (metres): the cut areas and the lines; the fills and texts of elements' own 2D;
/// and in a plan the outlines of what its module draws as marks instead (a stair's whole outline, forum 102), never drawn
/// from here, which a dimension's points hold on as they do on the lines.
/// </summary>
public sealed record ViewDrawing(List<DPolygon> Cuts, List<DLine> Lines, List<DFill>? Fills = null, List<DText>? Texts = null, List<DLine>? Outlines = null)
{
    /// <summary>The drawing moved <paramref name="dx"/> along x (a piece of a developed section laid at its station).</summary>
    public ViewDrawing Shifted(double dx)
    {
        if (Math.Abs(dx) < 1e-12) return this;
        var d = new Vec2(dx, 0);
        return new ViewDrawing(
            Cuts.Select(c => c with { Loops = c.Loops.Select(l => l.Select(p => p + d).ToArray()).ToList() }).ToList(),
            Lines.Select(l => l with { A = l.A + d, B = l.B + d }).ToList(),
            Fills?.Select(f => f with { Loops = f.Loops.Select(l => l.Select(p => p + d).ToArray()).ToList() }).ToList(),
            Texts?.Select(t => t with { At = t.At + d }).ToList());
    }

    /// <summary>Several pieces as one drawing.</summary>
    public static ViewDrawing Join(IReadOnlyList<ViewDrawing> pieces)
    {
        if (pieces.Count == 1) return pieces[0];
        var fills = pieces.Any(p => p.Fills != null) ? pieces.SelectMany(p => p.Fills ?? []).ToList() : null;
        var texts = pieces.Any(p => p.Texts != null) ? pieces.SelectMany(p => p.Texts ?? []).ToList() : null;
        return new ViewDrawing(pieces.SelectMany(p => p.Cuts).ToList(), pieces.SelectMany(p => p.Lines).ToList(), fills, texts);
    }

    public (Vec2 Min, Vec2 Max)? Bounds
    {
        get
        {
            var pts = Cuts.SelectMany(c => c.Loops.SelectMany(l => l)).Concat(Lines.SelectMany(l => new[] { l.A, l.B }))
                .Concat((Fills ?? []).SelectMany(f => f.Loops.SelectMany(l => l))).Concat((Texts ?? []).Select(t => t.At)).ToList();
            return pts.Count == 0 ? null : (new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y)));
        }
    }
}

/// <summary>
/// How a view sees: its frame (plans look down from the cut), whether it cuts,
/// how deep it projects (<see cref="Below"/>), from where lines are beyond (a plan's: below the cut; a section's or an
/// elevation's: along its look from its origin, what lies wholly farther drawn in the background pen, decision 721), and
/// for a plan how high overhead elements are drawn (<see cref="Above"/>).
/// </summary>
public sealed record ViewSpec(string Kind, ViewFrame Frame, bool Cut, double Below, double? BeyondFrom = null, double Above = 0, bool Hidden = true, bool Up = false)
{
    /// <summary>How far the drawing reaches sideways (along the frame's Right, from its origin); null: without end. One piece of a section developed along a polyline sees only between its ends.</summary>
    public (double Min, double Max)? Span { get; init; }
    /// <summary>How far the drawing reaches up and down (along the frame's Up, from its origin); null: without end. A section across an element sees only its window.</summary>
    public (double Min, double Max)? Rise { get; init; }
    /// <summary>
    /// A section that draws only what its plane cuts (issue #93, decision 721): nothing seen beyond it, no hidden lines, no
    /// silhouettes; its depth still bounds what the drawing's annotations and the 3D section box see.
    /// </summary>
    public bool CutOnly { get; init; }

    /// <summary>
    /// A plan cut at <paramref name="cutZ"/>, looking down; or, <paramref name="up"/>, looking up
    /// (a reflected ceiling plan: what is above the cut up to the range's top, seen from below,
    /// drawn the way the plan lies so the two lay over each other).
    /// </summary>
    public static ViewSpec Plan(double cutZ, RangeBands bands, bool hidden = true, bool up = false) =>
        new("plan", new ViewFrame(new Vec3(0, 0, cutZ), new Vec3(1, 0, 0), new Vec3(0, 1, 0), -Vec3.UnitZ), true, bands.Below, bands.BeyondFrom, bands.Above, hidden, up);

    /// <summary>
    /// A section along a line in plan, looking to its left-hand side (as drawn from <paramref name="a"/> to <paramref name="b"/>), as deep as asked;
    /// <paramref name="spanned"/>: seeing only between its two ends (a piece of a developed section).
    /// </summary>
    public static ViewSpec Section(Vec2 a, Vec2 b, double depth, bool hidden = true, bool spanned = false)
    {
        var along = (b - a).Normalized();
        var look = along.Perp; // left of the line
        var frame = new ViewFrame(new Vec3(a.X, a.Y, 0), new Vec3(along.X, along.Y, 0), Vec3.UnitZ, new Vec3(look.X, look.Y, 0));
        return new ViewSpec("section", frame, true, depth, Hidden: hidden) { Span = spanned ? (0, (b - a).Length) : null };
    }

    /// <summary>
    /// An elevation looking along <paramref name="dir"/> (a plan direction) from outside the model: nothing cut.
    /// <paramref name="originX"/>: where its x is measured from (along its Right, from the model's origin), so that what is
    /// drawn on it stays put when the model grows; without, from the model's middle as it is now.
    /// </summary>
    public static ViewSpec Elevation(Vec2 dir, (Vec3 Min, Vec3 Max) bounds, bool hidden = false, double? originX = null)
    {
        var d = dir.Normalized();
        var right = new Vec2(d.Y, -d.X); // looking along d, right is d turned clockwise
        // Origin outside the bounds, against the view, on the line through the world's origin along the view: the
        // drawing's x is the model's own (along right), whatever the model's extent, so what is drafted on an elevation
        // stays where it was drawn when the model grows (Studio's sketches on it among them).
        var c = (bounds.Min + bounds.Max) * 0.5;
        var r = (bounds.Max - bounds.Min).Length;
        var o = new Vec3(c.X - d.X * r, c.Y - d.Y * r, 0);
        if (originX is { } ox) { var rv = new Vec3(right.X, right.Y, 0); o += rv * (ox - Vec3.Dot(o, rv)); }
        return new("elevation", new ViewFrame(o, new Vec3(right.X, right.Y, 0), Vec3.UnitZ, new Vec3(d.X, d.Y, 0)), false, double.PositiveInfinity, Hidden: hidden);
    }
}

/// <summary>
/// The 2D drawing of a view (the old Lapin's drawing generator, on BubbleBIM
/// Pro's exact hidden-line removal): the cut areas of every part, their
/// outlines as cut lines, what is seen beyond the cut, the hidden lines, the
/// overhead band of a plan and what lies beyond its range's bottom. In a plan
/// doors and windows draw their symbols, and roofs their outline overhead (a roof
/// wholly under the cut, its body as seen from above: Views.Gather).
/// </summary>
public static class Generator
{
    /// <summary>
    /// Classes whose bodies hide nothing in a drawing (decision 3475): a bar's or a tendon's faces are no occluders of the hidden-line
    /// pass (<see cref="HiddenLines.Draw"/>'s thin), so thousands of bars are drawn against the concrete and their own cut only.
    /// </summary>
    public static readonly ClassSet ThinInDrawings = ["IfcReinforcingBar", "IfcTendon"];

    static bool Thin(DrawPart p) => ThinInDrawings.Contains(p.Class);

    /// <summary>A line in space whose role the drawing works out (a steel member's axis at LOD 100, decision 405).</summary>
    public const string StickRole = "stick";

    /// <summary>Classes drawn in plan by their own symbols instead of their cut.</summary>
    public static readonly ClassSet SymbolicInPlan = ["IfcDoor", "IfcWindow", "IfcRoof", "IfcGeographicElement", "IfcStair", "IfcRamp", "IfcPavement", "LapinPlanting", "LapinEntourage", "LapinFeatureLine", "IfcFurniture", "IfcShadingDevice", "IfcTransportElement", "LapinTrack", "LapinPlatform", "LapinTurnout", "LapinCrossing", "LapinLevelCrossing", "IfcVirtualElement", "LapinTunnelLining"];

    /// <summary>
    /// Classes a plan draws dashed when they lie wholly under its range (decision 435, a tester's report #115): foundations
    /// under the floor are drawn in the plan of their storey as hidden outlines, as a plan of a building shows what is under it.
    /// A foundation plan, whose range reaches them, cuts or sees them as any element.
    /// </summary>
    public static readonly HashSet<string> HiddenBelowInPlan = ["IfcFooting", "IfcPile"];

    /// <param name="seamKey">
    /// What a part's surface joins by (<see cref="MaterialDrawing.SeamKey"/>): where it goes on in one plane into a part of the
    /// same key, the edge between them is no line. Default: parts of one material (or, without one, of one class) join.
    /// </param>
    public static ViewDrawing Draw(IReadOnlyList<DrawPart> parts, ViewSpec v, IReadOnlyList<DrawSymbol>? symbols = null, Func<DrawPart, string?>? seamKey = null, IReadOnlyList<DrawSilhouette>? silhouettes = null)
    {
        seamKey ??= p => p.Material ?? " class:" + p.Class;
        if (v.Kind == "plan" && v.Up) return DrawUp(parts, v, seamKey);
        var cuts = new List<DPolygon>();
        var lines = new List<DLine>();
        var plan = v.Kind == "plan";
        var cutZ = v.Frame.Origin.Z;
        // Each part's height range, once.
        var zs = new Dictionary<Solid, (double Min, double Max)>(ReferenceEqualityComparer.Instance);
        (double Min, double Max) Z(Solid s)
        {
            if (zs.TryGetValue(s, out var z)) return z;
            if (s.Vertices.Length == 0) return zs[s] = (0, 0);
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (var p in s.Vertices) { lo = Math.Min(lo, p.Z); hi = Math.Max(hi, p.Z); }
            return zs[s] = (lo, hi);
        }

        // The primary set: what the cut and the projection below it see.
        var primary = parts.Where(p => plan ? p.CutInPlan || !SymbolicInPlan.Contains(p.Class) : !p.BySilhouette).Where(p =>
        {
            if (!plan) return true;
            var (z0, z1) = Z(p.Solid);
            return z0 < cutZ - 1e-9 && z1 > cutZ - v.Below - 1e-9;
        }).ToList();
        var (seen, areas, behind) = HiddenLines.Draw(primary.Select((p, i) => (p.Solid, i)).ToList(), v.Frame, v.Cut, v.Below, v.Hidden, primary.Select(seamKey).ToList(), v.Span, v.Rise, primary.Select(p => p.Smooth).ToList(), chords: true, thin: primary.Select(Thin).ToList());
        var areaOwner = new List<int>();
        foreach (var a in areas)
        {
            var p = primary[a.Owner];
            // The ground in a section (decision 3882): its line and a band of earth under it, not its whole body.
            if (!plan && p.CutBand is { } depth && depth > 0)
            {
                if (Band(a.Loops, depth) is not { } band) continue;
                areaOwner.Add(a.Owner);
                cuts.Add(new DPolygon(band.Loops, p.Element, p.Class, p.Key, p.Material));
                foreach (var (la, lb) in band.Lines) lines.Add(new DLine(la, lb, LineRole.Cut, p.Element, p.Class));
                continue;
            }
            areaOwner.Add(a.Owner);
            cuts.Add(new DPolygon(a.Loops, p.Element, p.Class, p.Key, p.Material));
            foreach (var loop in a.Loops)
                for (var i = 0; i < loop.Length; i++) lines.Add(new DLine(loop[i], loop[(i + 1) % loop.Length], LineRole.Cut, p.Element, p.Class));
        }
        // A cut line another part's corner stands on is split there: where a core running through meets the end of one
        // stopping at it, only the shared stretch is inside the material, and only that stretch may go (MaterialDrawing).
        lines = SplitAtCorners(lines, cuts);
        // A section or an elevation in the background from a distance on (decision 721): a part wholly farther than it.
        var near = new Dictionary<Solid, double>(ReferenceEqualityComparer.Instance);
        bool Far(Solid s, double from)
        {
            if (!near.TryGetValue(s, out var d0))
            {
                d0 = double.PositiveInfinity;
                foreach (var q in s.Vertices) d0 = Math.Min(d0, v.Frame.Depth(q));
                near[s] = d0;
            }
            return d0 > from + 1e-4;
        }
        // Cut only (decision 721): nothing seen beyond the plane, nor hidden behind it.
        if (!v.CutOnly)
        {
            foreach (var s in seen)
            {
                var p = primary[s.Owner];
                var beyond = v.BeyondFrom is { } bf && (plan ? Z(p.Solid).Max < cutZ - bf - 1e-4 : Far(p.Solid, bf));
                lines.Add(new DLine(s.A, s.B, beyond ? LineRole.Beyond : LineRole.Projection, p.Element, p.Class));
            }
            foreach (var s in behind) { var p = primary[s.Owner]; if (!p.NoHidden) lines.Add(new DLine(s.A, s.B, LineRole.Hidden, p.Element, p.Class)); }
        }

        if (plan && v.Above > 0)
        {
            // Overhead: what lies wholly above the cut, below Top (beams, a slab's edge over a void), seen from below as dashed lines.
            var over = parts.Where(p => p.CutInPlan || !SymbolicInPlan.Contains(p.Class)).Where(p => p.OverheadInPlan != "none").Where(p => { var (z0, _) = Z(p.Solid); return z0 > cutZ + 1e-6 && z0 < cutZ + v.Above - 1e-9; }).ToList();
            if (over.Count > 0)
            {
                var up = new ViewFrame(new Vec3(0, 0, cutZ), new Vec3(1, 0, 0), new Vec3(0, -1, 0), Vec3.UnitZ);
                var (oLines, _, _) = HiddenLines.Draw(over.Select((p, i) => (p.Solid, i)).ToList(), up, false, v.Above, keys: over.Select(seamKey).ToList(), smooth: over.Select(p => p.Smooth).ToList(), chords: true, thin: over.Select(Thin).ToList());
                var inside = new List<(double, double)>();
                foreach (var s in oLines)
                {
                    var p = over[s.Owner];
                    var line = new DLine(new Vec2(s.A.X, -s.A.Y), new Vec2(s.B.X, -s.B.Y), LineRole.Overhead, p.Element, p.Class);
                    if (p.OverheadInPlan != "open") { lines.Add(line); continue; }
                    // Only within the opening (forum topic 549): the pieces outside every cut area (the walls' hatch it bears on). A
                    // lintel's side lies on the wall's face, on the cut's edge: a piece is over the cut when a hair to either side of it is.
                    inside.Clear();
                    var d = line.B - line.A;
                    if (d.Length < 1e-9) continue;
                    var off = new Vec2(-d.Y, d.X) * (1e-4 / d.Length);
                    foreach (var c in cuts)
                    {
                        Polygon2.InsideIntervals(c.Loops, line.A + off, line.B + off, 0, 1, inside);
                        Polygon2.InsideIntervals(c.Loops, line.A - off, line.B - off, 0, 1, inside);
                    }
                    if (inside.Count == 0) { lines.Add(line); continue; }
                    foreach (var (t0, t1) in Polygon2.Outside([.. inside]))
                        if ((t1 - t0) * d.Length > 1e-6) lines.Add(line with { A = line.A + d * t0, B = line.A + d * t1 });
                }
            }
        }
        if (plan) lines = Covered(lines, parts, v, Z, cuts.Where((c, i) => primary[areaOwner[i]].Covers).Select(c => c.Loops.ToArray()));
        // Stray lines: projection longer than the drawing could hold (docs/transfer.md). Symbols are drawn, never stray.
        (Vec2, Vec2)? Box(IEnumerable<Vec2> ps) { var l = ps.ToList(); return l.Count == 0 ? null : (new Vec2(l.Min(p => p.X), l.Min(p => p.Y)), new Vec2(l.Max(p => p.X), l.Max(p => p.Y))); }
        var cutBox = Box(cuts.SelectMany(c => c.Loops).SelectMany(l => l));
        var modelBox = Box(primary.SelectMany(p => p.Solid.Vertices).Select(v.Frame.Map));
        if (modelBox is { } mb && v.Span is { } span) modelBox = (new Vec2(Math.Max(mb.Item1.X, span.Min), mb.Item1.Y), new Vec2(Math.Min(mb.Item2.X, span.Max), mb.Item2.Y));
        lines = DropStray(lines, cutBox, modelBox);
        if (plan && v.Hidden)
        {
            var low = parts.Where(p => HiddenBelowInPlan.Contains(p.Class) && Z(p.Solid).Max <= cutZ - v.Below + 1e-9).ToList();
            if (low.Count > 0)
            {
                var (edges, _, _) = HiddenLines.Draw(low.Select((p, i) => (p.Solid, i)).ToList(), v.Frame, false, ViewRanges.Unlimited, keys: low.Select(seamKey).ToList(), smooth: low.Select(p => p.Smooth).ToList(), chords: true, thin: low.Select(Thin).ToList());
                foreach (var e in edges) { var p = low[e.Owner]; lines.Add(new DLine(e.A, e.B, LineRole.Hidden, p.Element, p.Class)); }
            }
        }
        if (symbols != null)
            foreach (var sym in symbols.Where(s => s.Points3 != null))
            {
                // In front of the view and within its depth (a plan's: under its cut, above its range's bottom).
                var pts = sym.Points3!;
                if (plan ? pts.All(q => q.Z > cutZ + v.Above + 1e-9) || pts.All(q => q.Z < cutZ - v.Below - 1e-9)
                    : pts.All(q => Vec3.Dot(q - v.Frame.Origin, v.Frame.Dir) < -1e-6) || pts.All(q => Vec3.Dot(q - v.Frame.Origin, v.Frame.Dir) > v.Below + 1e-6)) continue;
                var mapped = pts.Select(v.Frame.Map).ToList();
                var role = sym.Role;
                if (role == StickRole)
                {
                    // Cut where the plane runs through it, overhead above a plan's cut, seen otherwise.
                    var d = pts.Select(q => Vec3.Dot(q - v.Frame.Origin, v.Frame.Dir)).ToList();
                    role = v.Cut && d.Min() <= 1e-9 && d.Max() >= -1e-9 ? LineRole.Cut : plan && pts.Min(q => q.Z) > cutZ ? LineRole.Overhead : LineRole.Projection;
                    if (!plan && role == LineRole.Projection && v.BeyondFrom is { } sbf && d.Min() > sbf + 1e-4) role = LineRole.Beyond;
                }
                // Cut only: a line in space draws only where the plane cuts it.
                if (v.CutOnly && role != LineRole.Cut) continue;
                for (var i = 0; i + 1 < mapped.Count; i++)
                {
                    var (a, b) = (mapped[i], mapped[i + 1]);
                    // Seen only between the view's ends (a piece of a jogged section, a section limited to its ends).
                    if (v.Span is { } sp && !ClipX(ref a, ref b, sp.Min, sp.Max)) continue;
                    lines.Add(new DLine(a, b, role, sym.Element, sym.Class, Own: sym.Own));
                }
            }
        if (plan && symbols != null)
        {
            var over = symbols.Where(s => s.Points3 == null && s.Under != null).Select(s => s.Under!.Value).DefaultIfEmpty(double.NaN).Min() is var lowest && double.IsFinite(lowest)
                ? new Overlying(primary, v.Frame, lowest, Z) : null;
            foreach (var sym in symbols.Where(s => s.Points3 == null))
            {
                var n = sym.Points.Count;
                for (var i = 0; i + 1 < n + (sym.Closed ? 1 : 0); i++)
                {
                    var l = new DLine(sym.Points[i], sym.Points[(i + 1) % n], sym.Role, sym.Element, sym.Class, Own: sym.Own);
                    if (over == null || sym.Under is not { } under) lines.Add(l);
                    else over.Clip(l, under, lines);
                }
            }
        }
        List<DFill>? fills = null;
        if (!plan && !v.CutOnly && silhouettes is { Count: > 0 }) DrawSilhouettes(silhouettes, v, lines, ref fills);
        return new ViewDrawing(cuts, lines, fills);
    }

    /// <summary>
    /// A plan's lines seen under the parts that cover them (<see cref="DrawPart.Covers"/>, forum topic 393, decisions 1640–1641). A
    /// window's sill is drawn by its element's symbol, so the hidden-line pass never sees its body and what it lies over (the
    /// parapet's layers under an exterior sill) would show through its outline: one under the cut and within the range masks its
    /// footprint (its outline from above, convex). A covering part the plan cuts (a reveal's piece) masks its cut areas
    /// (<paramref name="cutCovers"/>): the parapet's edges under it are not drawn dashed through its hatch. The seen, hidden and
    /// beyond lines of the bodies go there; cut and overhead lines stay, and the symbols, drawn after, are the element's own.
    /// </summary>
    static List<DLine> Covered(List<DLine> lines, IReadOnlyList<DrawPart> parts, ViewSpec v, Func<Solid, (double Min, double Max)> z, IEnumerable<Vec2[][]> cutCovers)
    {
        var cutZ = v.Frame.Origin.Z;
        var covers = new List<(Vec2[][] Rings, Vec2 Min, Vec2 Max)>();
        void Add(Vec2[][] rings)
        {
            var all = rings.SelectMany(r => r).ToList();
            if (all.Count >= 3) covers.Add((rings, new Vec2(all.Min(q => q.X), all.Min(q => q.Y)), new Vec2(all.Max(q => q.X), all.Max(q => q.Y))));
        }
        foreach (var p in parts)
        {
            if (!p.Covers || p.CutInPlan || !SymbolicInPlan.Contains(p.Class) || p.Solid.Vertices.Length < 3) continue;
            var (z0, z1) = z(p.Solid);
            if (z1 > cutZ + 1e-9 || z1 < cutZ - v.Below - 1e-9) continue;
            var hull = Polygon2.ConvexHull(p.Solid.Vertices.Select(v.Frame.Map));
            if (hull.Length >= 3) Add([hull]);
        }
        foreach (var rings in cutCovers) Add(rings);
        if (covers.Count == 0) return lines;
        var o = new List<DLine>(lines.Count);
        var inside = new List<(double, double)>();
        foreach (var l in lines)
        {
            if (l.Role is not (LineRole.Projection or LineRole.Hidden or LineRole.Beyond)) { o.Add(l); continue; }
            inside.Clear();
            double x0 = Math.Min(l.A.X, l.B.X), x1 = Math.Max(l.A.X, l.B.X), y0 = Math.Min(l.A.Y, l.B.Y), y1 = Math.Max(l.A.Y, l.B.Y);
            foreach (var c in covers)
                if (x1 >= c.Min.X && x0 <= c.Max.X && y1 >= c.Min.Y && y0 <= c.Max.Y)
                    Polygon2.InsideIntervals(c.Rings, l.A, l.B, 0, 1, inside);
            if (inside.Count == 0) { o.Add(l); continue; }
            var d = l.B - l.A;
            foreach (var (t0, t1) in Polygon2.Outside([.. inside]))
                if ((t1 - t0) * d.Length > 1e-6) o.Add(l with { A = l.A + d * t0, B = l.A + d * t1 });
        }
        return o;
    }

    /// <summary>
    /// What lies over the symbols of elements a plan's range holds under its level (<see cref="DrawSymbol.Under"/>, forum topic
    /// 367, post 5): the upward faces of the parts the plan sees, each at its lowest height, in a grid of cells. A symbol's line is
    /// drawn where no face of another element lies wholly higher than its element's top: a closed body's upward faces cover just
    /// what it covers seen from above, a slab's opening and a wall's door left open.
    /// </summary>
    sealed class Overlying
    {
        const double Cell = 2.0;
        readonly List<(Vec2[][] Rings, Vec2 Min, Vec2 Max, double Z, string Element)> faces = [];
        readonly Dictionary<(int, int), List<int>> grid = [];
        readonly List<int> large = [];
        readonly List<(double, double)> inside = [];
        readonly HashSet<int> near = [];

        public Overlying(IReadOnlyList<DrawPart> parts, ViewFrame frame, double lowest, Func<Solid, (double Min, double Max)> z)
        {
            foreach (var p in parts)
            {
                if (z(p.Solid).Max <= lowest + 1e-6) continue;
                foreach (var f in p.Solid.Faces)
                {
                    if (f.Normal.Z < 1e-3 || f.Outer.Length < 3) continue;
                    var low = double.PositiveInfinity;
                    foreach (var i in f.Outer) low = Math.Min(low, p.Solid.Vertices[i].Z);
                    if (low <= lowest + 1e-6) continue;
                    var rings = new Vec2[1 + f.Holes.Length][];
                    rings[0] = f.Outer.Select(i => frame.Map(p.Solid.Vertices[i])).ToArray();
                    for (var h = 0; h < f.Holes.Length; h++) rings[h + 1] = f.Holes[h].Select(i => frame.Map(p.Solid.Vertices[i])).ToArray();
                    var (min, max) = (new Vec2(rings[0].Min(q => q.X), rings[0].Min(q => q.Y)), new Vec2(rings[0].Max(q => q.X), rings[0].Max(q => q.Y)));
                    var at = faces.Count;
                    faces.Add((rings, min, max, low, p.Element));
                    var (c0, c1) = (CellOf(min), CellOf(max));
                    if ((long)(c1.X - c0.X + 1) * (c1.Y - c0.Y + 1) > 256) { large.Add(at); continue; }
                    for (var x = c0.X; x <= c1.X; x++)
                        for (var y = c0.Y; y <= c1.Y; y++)
                            (grid.TryGetValue((x, y), out var list) ? list : grid[(x, y)] = []).Add(at);
                }
            }
        }

        static (int X, int Y) CellOf(Vec2 p) => ((int)Math.Floor(p.X / Cell), (int)Math.Floor(p.Y / Cell));

        /// <summary>Adds to <paramref name="into"/> the pieces of <paramref name="l"/> nothing covers higher than <paramref name="under"/>.</summary>
        public void Clip(DLine l, double under, List<DLine> into)
        {
            Vec2 lo = new(Math.Min(l.A.X, l.B.X), Math.Min(l.A.Y, l.B.Y)), hi = new(Math.Max(l.A.X, l.B.X), Math.Max(l.A.Y, l.B.Y));
            near.Clear();
            var (c0, c1) = (CellOf(lo), CellOf(hi));
            if ((long)(c1.X - c0.X + 1) * (c1.Y - c0.Y + 1) > 4096) near.UnionWith(Enumerable.Range(0, faces.Count));
            else
                for (var x = c0.X; x <= c1.X; x++)
                    for (var y = c0.Y; y <= c1.Y; y++)
                        if (grid.TryGetValue((x, y), out var list)) near.UnionWith(list);
            near.UnionWith(large);
            inside.Clear();
            foreach (var i in near)
            {
                var f = faces[i];
                if (f.Z <= under + 1e-6 || f.Element == l.Element || hi.X < f.Min.X || lo.X > f.Max.X || hi.Y < f.Min.Y || lo.Y > f.Max.Y) continue;
                Polygon2.InsideIntervals(f.Rings, l.A, l.B, 0, 1, inside);
            }
            if (inside.Count == 0) { into.Add(l); return; }
            var d = l.B - l.A;
            foreach (var (t0, t1) in Polygon2.Outside([.. inside]))
                if ((t1 - t0) * d.Length > 1e-6) into.Add(l with { A = l.A + d * t0, B = l.A + d * t1 });
        }
    }

    /// <summary>A segment clipped to x within <paramref name="x0"/>..<paramref name="x1"/>; false when nothing of it lies there.</summary>
    static bool ClipX(ref Vec2 a, ref Vec2 b, double x0, double x1)
    {
        if (Math.Max(a.X, b.X) < x0 - 1e-9 || Math.Min(a.X, b.X) > x1 + 1e-9) return false;
        var d = b - a;
        if (Math.Abs(d.X) < 1e-12) return true;
        var (t0, t1) = ((x0 - a.X) / d.X, (x1 - a.X) / d.X);
        if (t0 > t1) (t0, t1) = (t1, t0);
        var (s0, s1) = (Math.Max(0, t0), Math.Min(1, t1));
        if (s1 - s0 < 1e-12) return false;
        (a, b) = (a + d * s0, a + d * s1);
        return true;
    }

    /// <summary>
    /// The silhouettes an elevation or a section sees (decision 341): each figure in front of the view's depth (a section's
    /// beyond its cut), within its span, laid flat at its foot's place as seen lines, with its fill under them.
    /// </summary>
    static void DrawSilhouettes(IReadOnlyList<DrawSilhouette> silhouettes, ViewSpec v, List<DLine> lines, ref List<DFill>? fills)
    {
        var f = v.Frame;
        foreach (var s in silhouettes)
        {
            var depth = Vec3.Dot(s.Shape.At - f.Origin, f.Dir);
            if (v.Cut ? depth < 0 || depth > v.Below : depth > v.Below) continue;
            // Farther than the view's background distance (decision 721): in the background pen.
            var role = v.BeyondFrom is { } bf && depth > bf + 1e-4 ? LineRole.Beyond : LineRole.Projection;
            var c = f.Map(s.Shape.At);
            if (v.Span is { } span && (c.X < span.Min || c.X > span.Max)) continue;
            if (v.Rise is { } rise && (c.Y > rise.Max)) continue;
            var strokes = s.Shape.Side;
            var sign = 1.0;
            if (!s.Shape.Facing)
            {
                var a = s.Shape.Axis!.Value;
                var along = a.X * f.Right.X + a.Y * f.Right.Y;
                var across = -a.Y * f.Right.X + a.X * f.Right.Y;
                if (Math.Abs(along) >= Math.Abs(across)) sign = along < 0 ? -1 : 1;
                else { strokes = s.Shape.Front!; sign = across < 0 ? -1 : 1; }
            }
            foreach (var st in strokes)
            {
                var n = st.Points.Count;
                if (n < 2) continue;
                var pts = new Vec2[n];
                for (var i = 0; i < n; i++) pts[i] = new Vec2(c.X + sign * st.Points[i].X, c.Y + st.Points[i].Y);
                for (var i = 0; i + 1 < n + (st.Closed ? 1 : 0); i++) lines.Add(new DLine(pts[i], pts[(i + 1) % n], role, s.Element, s.Class, Own: s.Own));
                if (st.Closed && n >= 3 && s.Fill != null) (fills ??= []).Add(new DFill([pts], s.Element, s.Class, s.Fill));
            }
        }
    }

    /// <summary>
    /// A plan looking up: the cut at the plan's height seen from below, and
    /// what lies above it up to the range's top (soffits, beams, formwork) as
    /// seen lines. Seen from below the drawing would come out mirrored; it is
    /// turned back, so it lies as the plan does (the reflected ceiling plan's
    /// convention). No symbols: doors and windows are a plan's.
    /// </summary>
    static ViewDrawing DrawUp(IReadOnlyList<DrawPart> parts, ViewSpec v, Func<DrawPart, string?> seamKey)
    {
        var cutZ = v.Frame.Origin.Z;
        var reach = v.Above > 0 ? v.Above : ViewRanges.Unlimited;
        var primary = parts.Where(p => p.CutInPlan || !SymbolicInPlan.Contains(p.Class)).Where(p =>
        {
            if (p.Solid.Vertices.Length == 0) return false;
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            foreach (var q in p.Solid.Vertices) { lo = Math.Min(lo, q.Z); hi = Math.Max(hi, q.Z); }
            return hi > cutZ + 1e-9 && lo < cutZ + reach - 1e-9;
        }).ToList();
        var up = new ViewFrame(new Vec3(0, 0, cutZ), new Vec3(1, 0, 0), new Vec3(0, -1, 0), Vec3.UnitZ);
        var (seen, areas, behind) = HiddenLines.Draw(primary.Select((p, i) => (p.Solid, i)).ToList(), up, true, reach, v.Hidden, primary.Select(seamKey).ToList(), smooth: primary.Select(p => p.Smooth).ToList(), chords: true, thin: primary.Select(Thin).ToList());
        static Vec2 F(Vec2 p) => new(p.X, -p.Y);
        var cuts = new List<DPolygon>();
        var lines = new List<DLine>();
        var areaOwner = new List<int>();
        foreach (var a in areas)
        {
            var p = primary[a.Owner];
            areaOwner.Add(a.Owner);
            var loops = a.Loops.Select(l => l.Select(F).Reverse().ToArray()).ToList();
            cuts.Add(new DPolygon(loops, p.Element, p.Class, p.Key, p.Material));
            foreach (var loop in loops)
                for (var i = 0; i < loop.Length; i++) lines.Add(new DLine(loop[i], loop[(i + 1) % loop.Length], LineRole.Cut, p.Element, p.Class));
        }
        lines = SplitAtCorners(lines, cuts);
        foreach (var s in seen) { var p = primary[s.Owner]; lines.Add(new DLine(F(s.A), F(s.B), LineRole.Projection, p.Element, p.Class)); }
        foreach (var s in behind) { var p = primary[s.Owner]; if (!p.NoHidden) lines.Add(new DLine(F(s.A), F(s.B), LineRole.Hidden, p.Element, p.Class)); }
        return new ViewDrawing(cuts, lines);
    }

    /// <summary>
    /// A cut area (even-odd loops, view metres, up the view's y) kept only within <paramref name="depth"/> of the ground's line: under
    /// its boundary above each point (the area less itself moved down by the depth), and beside each upright face of it standing
    /// over lower ground (a platform's cut, a cutting's wall), as wide as the depth, down to the band under the lower ground, so
    /// the band runs on unbroken round a pit as the body does in 3D (in-app reports #394–#395, decision 5103). Its loops, and the
    /// sides to draw as cut lines: those of the area itself (its top, its upright faces, its ends), not the band's inner edges.
    /// Null when nothing is left.
    /// </summary>
    public static (List<Vec2[]> Loops, List<(Vec2 A, Vec2 B)> Lines)? Band(IReadOnlyList<Vec2[]> loops, double depth)
    {
        const double eps = 1e-6;
        var down = new Vec2(0, -depth);
        // What lies deeper than the band: the area moved down by the depth, less the earth beside each upright face of the ground
        // standing over lower ground (as wide as the depth, from the top down to a depth under the lower ground), each its own shape.
        var core = new List<RegionBooleans.Seg>();
        foreach (var l in loops)
            for (var i = 0; i < l.Length; i++)
                core.Add(new(l[i] + down, l[(i + 1) % l.Length] + down, 1, 0));
        var beside = 0;
        foreach (var l in loops)
            for (var i = 0; i < l.Length; i++)
            {
                var (a, b) = (l[i], l[(i + 1) % l.Length]);
                if (Math.Abs(a.X - b.X) > eps || Math.Abs(a.Y - b.Y) < eps) continue;
                var x = a.X;
                var (left, right) = (TopAt(loops, x - eps), TopAt(loops, x + eps));
                if (left == null || right == null || Math.Abs(left.Value - right.Value) < eps) continue;
                // The earth stands on the higher side; the face runs from the lower ground up to the higher.
                var side = left > right ? -1.0 : 1.0;
                var (lo, hi) = (Math.Max(Math.Min(a.Y, b.Y), Math.Min(left.Value, right.Value)), Math.Min(Math.Max(a.Y, b.Y), Math.Max(left.Value, right.Value)));
                if (hi - lo < eps) continue;
                var (x0, x1) = side < 0 ? (x - depth, x) : (x, x + depth);
                var (y0, y1) = (lo - depth, hi + eps);
                beside++;
                Vec2[] r = [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];
                for (var k = 0; k < 4; k++) core.Add(new(r[k], r[(k + 1) % 4], 2, beside));
            }
        var deep = beside == 0 ? null : RegionBooleans.Apply(core, beside + 1, RegionBooleans.Op.Subtract);
        var segs = new List<RegionBooleans.Seg>();
        foreach (var l in loops)
            for (var i = 0; i < l.Length; i++) segs.Add(new(l[i], l[(i + 1) % l.Length], 0, 0));
        if (deep == null) segs.AddRange(core.Select(c => c with { Operand = 1 }));
        else
            foreach (var ring in deep.SelectMany(r => r.Holes.Prepend(r.Outer)))
                for (var i = 0; i < ring.Pts.Count; i++) segs.Add(new(ring.Pts[i], ring.Pts[(i + 1) % ring.Pts.Count], 1, 1));
        var regions = RegionBooleans.Apply(segs, 2, RegionBooleans.Op.Subtract);
        if (regions.Count == 0) return null;
        var outLoops = new List<Vec2[]>();
        var outLines = new List<(Vec2, Vec2)>();
        foreach (var ring in regions.SelectMany(r => r.Holes.Prepend(r.Outer)))
        {
            outLoops.Add([.. ring.Pts]);
            for (var i = 0; i < ring.Pts.Count; i++)
                if (ring.Tags[i] == 0) outLines.Add((ring.Pts[i], ring.Pts[(i + 1) % ring.Pts.Count]));
        }
        return (outLoops, outLines);
    }

    /// <summary>The highest point of even-odd loops over <paramref name="x"/>, or null where none reaches.</summary>
    static double? TopAt(IReadOnlyList<Vec2[]> loops, double x)
    {
        double? top = null;
        foreach (var l in loops)
            for (var i = 0; i < l.Length; i++)
            {
                var (a, b) = (l[i], l[(i + 1) % l.Length]);
                if (x < Math.Min(a.X, b.X) || x > Math.Max(a.X, b.X) || Math.Abs(b.X - a.X) < 1e-12) continue;
                var y = a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X);
                if (top == null || y > top) top = y;
            }
        return top;
    }

    /// <summary>
    /// The cut lines split at every corner of a cut area that stands on them
    /// (a T junction): a long side shared only in part with a neighbour becomes
    /// the stretch it shares and the stretches it does not, so the shared one
    /// can be left out where the material goes on. Lines of other roles are
    /// kept as they are.
    /// </summary>
    public static List<DLine> SplitAtCorners(List<DLine> lines, IReadOnlyList<DPolygon> cuts, double tol = 1e-6)
    {
        const double Cell = 0.5;
        var grid = new Dictionary<(long, long), List<Vec2>>();
        static (long, long) Key(Vec2 p) => ((long)Math.Floor(p.X / Cell), (long)Math.Floor(p.Y / Cell));
        foreach (var c in cuts)
            foreach (var loop in c.Loops)
                foreach (var v in loop)
                {
                    var k = Key(v);
                    (grid.TryGetValue(k, out var l) ? l : grid[k] = []).Add(v);
                }
        if (grid.Count == 0) return lines;
        var result = new List<DLine>(lines.Count);
        var at = new List<double>();
        foreach (var line in lines)
        {
            var d = line.B - line.A;
            var len2 = d.X * d.X + d.Y * d.Y;
            if (line.Role != LineRole.Cut || len2 < tol * tol) { result.Add(line); continue; }
            at.Clear();
            var (lo, hi) = (Key(new Vec2(Math.Min(line.A.X, line.B.X) - tol, Math.Min(line.A.Y, line.B.Y) - tol)), Key(new Vec2(Math.Max(line.A.X, line.B.X) + tol, Math.Max(line.A.Y, line.B.Y) + tol)));
            var len = Math.Sqrt(len2);
            void Try(Vec2 v)
            {
                var w = v - line.A;
                var t = (w.X * d.X + w.Y * d.Y) / len2;
                if (t * len <= tol || (1 - t) * len <= tol) return;
                var off = Math.Abs(w.X * d.Y - w.Y * d.X) / len;
                if (off <= tol) at.Add(t);
            }
            // A line crossing more cells than there are corners in the grid: every corner tried, not every cell walked. A wall
            // carried on some 31,000 km (forum topic 516) walked 6·10⁷ cells per line, and the plan never came.
            if ((double)(hi.Item1 - lo.Item1 + 1) + (hi.Item2 - lo.Item2 + 1) > grid.Count)
                foreach (var pts in grid.Values) foreach (var v in pts) Try(v);
            // Only the cells along the line (within tol of it), column by column: its whole bounding box was some
            // 4·10⁶ cells for a kilometre's diagonal (a terrain's cut line in a site section).
            else for (var x = lo.Item1; x <= hi.Item1; x++)
            {
                double ya, yb;
                if (Math.Abs(d.X) < 1e-12) (ya, yb) = (Math.Min(line.A.Y, line.B.Y), Math.Max(line.A.Y, line.B.Y));
                else
                {
                    var t0 = Math.Clamp((x * Cell - tol - line.A.X) / d.X, 0, 1);
                    var t1 = Math.Clamp(((x + 1) * Cell + tol - line.A.X) / d.X, 0, 1);
                    (ya, yb) = (Math.Min(line.A.Y + d.Y * t0, line.A.Y + d.Y * t1), Math.Max(line.A.Y + d.Y * t0, line.A.Y + d.Y * t1));
                }
                var (y0, y1) = (Math.Max(lo.Item2, (long)Math.Floor((ya - tol) / Cell)), Math.Min(hi.Item2, (long)Math.Floor((yb + tol) / Cell)));
                for (var y = y0; y <= y1; y++)
                {
                    if (!grid.TryGetValue((x, y), out var pts)) continue;
                    foreach (var v in pts) Try(v);
                }
            }
            if (at.Count == 0) { result.Add(line); continue; }
            at.Sort();
            var from = 0.0;
            foreach (var t in at)
            {
                if ((t - from) * len <= tol) continue;
                result.Add(line with { A = line.A + d * from, B = line.A + d * t });
                from = t;
            }
            result.Add(line with { A = line.A + d * from });
        }
        return result;
    }

    /// <summary>
    /// Projected lines (seen, beyond, hidden, overhead; not cuts nor symbols such
    /// as a terrain's contours), longer than 1.5 × the larger diagonal of the cut
    /// area and of the projected model, are left out: numerical strays of the
    /// projection. Without either extent, all stay.
    /// </summary>
    public static List<DLine> DropStray(List<DLine> lines, (Vec2 Min, Vec2 Max)? cut, (Vec2 Min, Vec2 Max)? model)
    {
        var diag = Math.Max(cut is { } c ? (c.Max - c.Min).Length : 0, model is { } m ? (m.Max - m.Min).Length : 0);
        if (!(diag > 1e-9)) return lines;
        var limit = 1.5 * diag;
        return lines.Where(l => l.Role is not (LineRole.Projection or LineRole.Beyond or LineRole.Hidden or LineRole.Overhead) || (l.B - l.A).Length <= limit).ToList();
    }
}
