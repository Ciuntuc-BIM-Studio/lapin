using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// Columns: an IfcColumn stands at a point of its storey, turned by its
/// rotation, its section from its IfcColumnType, as tall as the storey (or
/// its type's or its own height).
/// </summary>
public static class Columns
{
    public static Entity CreateType(IEdit edit, string? name, Section section, double? height, string material = "Reinforced concrete")
    {
        var label = SizeNames.Of(edit.Model, section);
        var attrs = new JsonObject { ["section"] = section.ToJson(), ["material"] = Materials.Ensure(edit, material).Id };
        if (height != null) attrs["height"] = height;
        var type = new Entity(edit.NewId(), IfcClass.ColumnType, string.IsNullOrWhiteSpace(name) ? $"Column {label}" : name.Trim(), attrs, "COLUMN");
        edit.Add(type);
        return type;
    }

    public static Entity DefaultType(IEdit edit) => CreateType(edit, null, Section.Rectangle(0.3, 0.3), null);

    public static (Section Section, string? Material, double Height) Spec(IModelView m, Entity column)
    {
        var type = Place.TypeOf(m, column.Id);
        var section = Section.From(type?.Attrs["section"]) ?? Section.Rectangle(0.3, 0.3);
        var height = column.NumOrNull("height") ?? type?.NumOrNull("height") ?? Place.StoreyHeight(m, column);
        return (section, type?.Str("material"), height);
    }

    /// <summary>
    /// The column as built (docs/plan-attach-to.md §3.6): its ends attached to bodies read now. Its own body and what is
    /// measured from it (quantities, rebar, faces, the analytical line, IFC) read this; what other elements read of it (its
    /// envelope, its drawn height for a beam's span, a steel member's axis) stays on <see cref="Spec"/>, so no build goes round
    /// in a circle. Without services, or attachments, the column as drawn.
    /// </summary>
    public static BuiltColumn Built(IModelView m, Entity column, IServices? services) => ColumnEnds.Of(m, column, services);

    /// <summary>The envelope a column cuts other elements with: as drawn (<see cref="Spec"/>), never as attached.</summary>
    public static Solid? Envelope(Entity column, IModelView m) => Envelope(column, m, true);

    /// <param name="withLayers">With its finish layers (decision 719): their outline, so a wall round the column stops at its plaster; false: the core's.</param>
    static Solid? Envelope(Entity column, IModelView m, bool withLayers)
    {
        var (section, _, height) = Spec(m, column);
        var z = Place.Elevation(m, column) + column.Num("baseOffset");
        var outline = withLayers && Layers(m, column) is { Count: > 0 } layers ? ColumnWraps.Shapes(section, layers).Outline : section.Outline();
        return Prism.ExtrudeFootprint(Place.Placed(outline, Place.Point(column), column.Num("rotation")), z, height, "column");
    }

    /// <summary>The finish layers its type lays round it (decision 719); none for a column placed by an IFC or without a type.</summary>
    public static IReadOnlyList<WrapLayer> Layers(IModelView m, Entity column) =>
        column.Attrs["at"] is null || StoredBodies.Has(column) ? [] : ColumnLayers.Read(Place.TypeOf(m, column.Id));

    public static ElementGeometry? Geometry(Entity column, IModelView m, IServices? services)
    {
        var (section, material, _) = Spec(m, column);
        var built = Built(m, column, services);
        // Its capital and drop panel (decision 1019): the shaft stops under them, the column's top where it was.
        var head = ColumnHeads.Of(m, column);
        if (built.Shaped) return Attached(column, m, services, built, head);
        if (Envelope(column, m, false) is not { } solid) return new ElementGeometry([], Diagnostics: ["The column has no height."]);
        // At LOD 400 the real section (decision 415); every other reader the light one, with the same box.
        var fine = services?.Get<GeometryOptions>()?.Fine == true;
        var (outlineOf, holes) = fine ? section.Real() : (section.Outline(), section.Holes());
        if (fine && holes.Count == 0)
        {
            var (z, h) = (Place.Elevation(m, column) + column.Num("baseOffset"), Spec(m, column).Height);
            solid = Prism.ExtrudeFootprint(Polygon2.EnsureCcw(Place.Placed(outlineOf, Place.Point(column), column.Num("rotation")).ToList()), z, h, "column") ?? solid;
        }
        // A hollow section stands open inside (decision 268); the envelope a column cuts with stays whole.
        if (holes.Count > 0)
        {
            var z = Place.Elevation(m, column) + column.Num("baseOffset");
            IReadOnlyList<Vec3> Up(IEnumerable<Vec2> ring) => Place.Placed(ring, Place.Point(column), column.Num("rotation")).Select(p => p.At(z)).ToList();
            solid = Prism.Extrude(Up(outlineOf), holes.Select(Up).ToList(), new Vec3(0, 0, Spec(m, column).Height), "column") ?? solid;
        }
        var problems = new List<string>(built.Problems);
        double? top = null;
        if (head != null)
        {
            var (z, h) = (Place.Elevation(m, column) + column.Num("baseOffset"), Spec(m, column).Height);
            if (h - head.Height > 0.01 && Prism.ExtrudeFootprint(Place.Placed(ColumnHeads.ShaftOutline(section, head), Place.Point(column), column.Num("rotation")), z, h - head.Height, "column") is { } shaft)
                (solid, top) = (shaft, z + h);
            else { problems.Add("The column is not taller than its capital and drop panel: they are left off."); head = null; }
        }
        return Finish(column, m, services, section, material, solid, problems, head, top);
    }

    static ElementGeometry Finish(Entity column, IModelView m, IServices? services, Section section, string? material, Solid solid, List<string> problems, ColumnHead? head = null, double? top = null)
    {
        var own = new List<GeometryPart> { new(column.Name, Materials.ColorOf(m, material), solid, material, "body") };
        var plan = new List<PlanItem>();
        if (head != null && top is { } t)
            foreach (var (key, name, s, outline) in ColumnHeads.Solids(section, head, Place.Point(column), column.Num("rotation"), t))
            {
                own.Add(new GeometryPart(name, Materials.ColorOf(m, material), s, material, key));
                // Over the plan's cut, drawn as overhead (a drop panel's outline dashed in a floor plan).
                plan.Add(new PlanItem("overhead", true, outline));
            }
        own.AddRange(LayerParts(column, m, services, section, problems, head != null && top is { } t2 ? t2 - head.Height : null));
        var parts = CutPriorities.Apply(column, m, services, own, problems);
        // The walls' and floors' layers reaching into it and set to cut (forum topic 89).
        parts = LayerExtentCuts.Apply(column, m, services, parts, problems);
        var footprint = Place.Placed(section.Outline(), Place.Point(column), column.Num("rotation"));
        plan.Insert(0, new PlanItem("cut", true, footprint));
        return new ElementGeometry(parts, plan, [Place.Point(column)], problems.Count > 0 ? problems : null) { FineShape = section.HasRealShape };
    }

    /// <summary>A solid less what is over <paramref name="z"/> (an attached shaft under its head, a finish layer stopping there), by the boolean library; whole, with a problem, without it.</summary>
    static Solid? Below(Solid solid, double z, IServices? services, List<string> problems)
    {
        if (Measure.Bounds(solid) is not { } b || b.Max.Z <= z + 1e-9) return solid;
        if (services?.Get<ISolidBooleans>() is not { } booleans) { problems.Add("A column's head over an attached or layered shaft needs the boolean library (manifold), missing here."); return solid; }
        var box = Prism.ExtrudeFootprint([new Vec2(b.Min.X - 1, b.Min.Y - 1), new Vec2(b.Max.X + 1, b.Min.Y - 1), new Vec2(b.Max.X + 1, b.Max.Y + 1), new Vec2(b.Min.X - 1, b.Max.Y + 1)], z, b.Max.Z - z + 1, "head");
        if (box == null) return solid;
        try { return booleans.Difference(solid, [box], solid.Tag); }
        catch (InvalidOperationException ex) { problems.Add($"The column's shaft could not be cut under its head ({ex.Message})."); return solid; }
    }

    /// <summary>
    /// Its finish layers as parts (decision 719): each layer's rings round the core (<see cref="ColumnWraps.Shapes"/>) between the
    /// column's ends as built (attached ends cut them as they cut the core), keyed layer:1, layer:2… outward, in their materials.
    /// </summary>
    static IEnumerable<GeometryPart> LayerParts(Entity column, IModelView m, IServices? services, Section section, List<string> problems, double? under = null)
    {
        var layers = Layers(m, column);
        if (layers.Count == 0) yield break;
        var built = Built(m, column, services);
        var (shapes, _) = ColumnWraps.Shapes(section, layers);
        for (var i = 0; i < shapes.Count; i++)
        {
            var l = layers[i];
            var name = l.Name ?? m.Get(l.Material)?.Name ?? $"Layer {i + 1}";
            foreach (var region in shapes[i])
            {
                var placed = region.Select(r => ColumnWraps.Placed(column, r)).ToList();
                if (ColumnEnds.Body(built, placed[0], placed.Skip(1).ToList(), services, problems) is { } whole && (under is { } u ? Below(whole, u, services, problems) : whole) is { } ring)
                    yield return new GeometryPart(name, Materials.ColorOf(m, l.Material), ring, l.Material, ColumnLayers.PartKey(i));
            }
        }
    }

    /// <summary>A column whose ends are attached (docs/plan-attach-to.md §3.3): the prism between its ends as built, cut by the cut order as any column; under its head, its shaft cut level where the head starts.</summary>
    static ElementGeometry Attached(Entity column, IModelView m, IServices? services, BuiltColumn built, ColumnHead? head)
    {
        var problems = new List<string>(built.Problems);
        var fine = services?.Get<GeometryOptions>()?.Fine == true;
        var (outer, holes) = ColumnEnds.Rings(column, built.Section, fine);
        if (ColumnEnds.Body(built, outer, holes, services, problems) is not { } solid)
            return new ElementGeometry([], Diagnostics: [.. problems, "The column has no height."]);
        double? top = null;
        if (head != null)
        {
            if (built.Height - head.Height > 0.01 && Below(solid, built.Top.Axis - head.Height, services, problems) is { } shaft) (solid, top) = (shaft, built.Top.Axis);
            else { problems.Add("The column is not taller than its capital and drop panel: they are left off."); head = null; }
        }
        return Finish(column, m, services, built.Section, built.Material, solid, problems, head, top);
    }

    public static IEnumerable<QuantitySet> Quantities(Entity column, ElementGeometry? g, IModelView m)
    {
        if (g == null || g.Parts.Count == 0) yield break;
        // Measured from the column as built (its attached ends), the one its geometry was just built from.
        var built = ColumnEnds.LastOf(m, column);
        var (section, height) = (built.Section, built.Height);
        // The body the views draw has sharp corners: the real section holds RealRatio more (decision 418).
        var net = g.Parts.Where(p => !IsLayer(p.Key)).Sum(p => Measure.Volume(p.Solid)) * section.RealRatio;
        // A head (decision 1019): the shaft under it, the head's own volume worked out from its sizes.
        var head = g.Parts.Any(p => p.Key is ColumnHeads.CapitalKey or ColumnHeads.DropKey) ? ColumnHeads.Of(m, column) : null;
        var gross = head != null ? section.Area * (height - head.Height) + ColumnHeads.Volume(section, head) : section.Area * height;
        yield return new QuantitySet("Qto_ColumnBaseQuantities",
        [
            new("Length", height, "LENGTH"),
            new("CrossSectionArea", section.Area, "AREA", "Cross section"),
            new("GrossVolume", gross, "VOLUME", "Gross volume"),
            new("NetVolume", net, "VOLUME", "Net volume"),
        ]);
        if (head != null)
            foreach (var (key, l, w, h) in new[] { (ColumnHeads.CapitalKey, head.Capital?.Length, head.Capital?.Width, head.Capital?.Height), (ColumnHeads.DropKey, head.Drop?.Length, head.Drop?.Width, head.Drop?.Thickness) })
            {
                var mine = g.Parts.Where(p => p.Key == key).ToList();
                if (mine.Count == 0 || l == null) continue;
                yield return new QuantitySet("Lapin_ColumnHeadQuantities",
                [
                    new("Length", l.Value, "LENGTH"), new("Width", w!.Value, "LENGTH"), new("Height", h!.Value, "LENGTH"),
                    new("NetVolume", mine.Sum(p => Measure.Volume(p.Solid)), "VOLUME", "Net volume"),
                ], key, mine[0].Name, mine[0].Material);
            }
        // Its finish layers (decision 719), each measured from its own parts: thickness, the area it covers, its volume.
        var layers = Layers(m, column);
        for (var i = 0; i < layers.Count; i++)
        {
            var key = ColumnLayers.PartKey(i);
            var mine = g.Parts.Where(p => p.Key == key).ToList();
            if (mine.Count == 0) continue;
            var v = mine.Sum(p => Measure.Volume(p.Solid));
            var t = layers[i].Thickness;
            yield return new QuantitySet("Lapin_ColumnLayerQuantities",
            [
                new("Width", t, "LENGTH"),
                new("NetSideArea", v / t, "AREA", "Net side area"),
                new("NetVolume", v, "VOLUME", "Net volume"),
            ], key, mine[0].Name, layers[i].Material);
        }
    }

    static bool IsLayer(string? key) => key != null && key.StartsWith("layer:", StringComparison.Ordinal);
}

/// <summary>
/// Where a beam runs clear of the columns on its axis (decision 225): the
/// stations along its <see cref="PathCurve"/> inside each column that reaches
/// its height (<see cref="Columns"/>, merged, in order), the clear span
/// <see cref="S0"/>…<see cref="S1"/> between the faces of the columns its
/// ends stand in (the whole axis where none does), and the pieces of the span
/// outside the columns it passes through. The axis the user drew stays from
/// column axis to column axis; the body, the plan outline, the stirrups and
/// the quantities take the span.
/// </summary>
public sealed record BeamSpan(PathCurve Curve, double S0, double S1, IReadOnlyList<(double In, double Out)> Columns)
{
    public bool TrimmedStart => S0 > 1e-9;
    public bool TrimmedEnd => S1 < Curve.Length - 1e-9;
    /// <summary>Shorter than a millimetre: the beam lies in columns.</summary>
    public bool Empty => S1 - S0 <= 1e-3;
    public Vec2 Start => Curve.PointAt(S0);
    public Vec2 End => Curve.PointAt(S1);

    /// <summary>The parts of the span outside the columns it passes through, in order along the axis.</summary>
    public List<(double A, double B)> Pieces
    {
        get
        {
            var o = new List<(double, double)>();
            if (Empty) return o;
            var at = S0;
            foreach (var (s, e) in Columns)
            {
                if (e <= S0 || s >= S1) continue;
                if (s - at > 1e-6) o.Add((at, s));
                at = Math.Max(at, e);
            }
            if (S1 - at > 1e-6) o.Add((at, S1));
            return o;
        }
    }

    /// <summary>The clear length: the pieces together.</summary>
    public double ClearLength => Pieces.Sum(p => p.B - p.A);
}

/// <summary>
/// A sloped beam's top (decision 3778): the plane over its axis, at <see cref="Top"/> at the axis's start <see cref="A"/>,
/// rising <see cref="Rise"/> per metre along its plan direction <see cref="U"/> (<see cref="PlanLength"/> long); its section
/// square to the axis, <see cref="VerticalDepth"/> deep vertically (the depth over <see cref="Cos"/>).
/// </summary>
public sealed record BeamSlope(Vec2 A, Vec2 U, double PlanLength, double Top, double Rise, double Cos, double VerticalDepth)
{
    /// <summary>The top of the body over a plan point (its sides are plumb, so the same across the beam).</summary>
    public double TopAt(Vec2 p) => Top + Rise * Vec2.Dot(p - A, U);

    /// <summary>A plan length along the axis as its length along the slope.</summary>
    public double True(double plan) => plan / Cos;

    /// <summary>The slope's angle, degrees (positive rising from start to end).</summary>
    public double Degrees => Math.Atan(Rise) * 180 / Math.PI;
}

/// <summary>
/// Beams: an IfcBeam runs along its axis, its section from its IfcBeamType,
/// its top at the level above its storey (plus its own offset). Beams join
/// in plan at corners and in T as walls do; a beam is a path element. Drawn
/// from column axis to column axis, a beam stops at the columns' faces
/// (<see cref="SpanOf"/>).
/// </summary>
public static class Beams
{
    /// <summary>A beam's attribute (true): its body runs its whole axis, through the columns on it, as the model it was received from has it.</summary>
    public const string ThroughColumnsKey = "throughColumns";

    /// <summary>The stirrups and the body sample a curved axis this far apart to find a column's faces.</summary>
    const double SampleStep = 0.005;

    /// <summary>
    /// The beam's clear span and the columns on its axis: every column whose
    /// height reaches the beam's (<see cref="Columns.Spec"/>, its storey's
    /// elevation and its base offset) and whose footprint the axis crosses.
    /// </summary>
    public static BeamSpan SpanOf(IModelView m, Entity beam) => Spans.Get(beam, m, v => Solve(v, beam));

    /// <summary>Every beam's span, once per revision with what it read: its body, its envelope (asked by every element it may cut), its faces, its stirrups and its quantities ask.</summary>
    static readonly RevisionCache<BeamSpan> Spans = new();
    static readonly RevisionCache<Solid?> Envelopes = new();

    static BeamSpan Solve(IModelView m, Entity beam)
    {
        var c = PathCurve.Of(beam);
        var length = c.Length;
        var slope = SlopeOf(m, beam);
        var top = Top(m, beam);
        var bottom = top - Spec(m, beam).Section.Depth;
        // A sloped beam (decision 3780): a column is read when it reaches the beam's height over the stretch of the axis inside it.
        if (slope != null) (top, bottom) = (Math.Max(slope.TopAt(c.Start), slope.TopAt(c.End)), Math.Min(slope.TopAt(c.Start), slope.TopAt(c.End)) - slope.VerticalDepth);
        var hits = new List<(double In, double Out)>();
        // A beam kept as its body came (ThroughColumns: received from triangles, running into its columns as its model has it).
        if (length > 1e-9 && !beam.Bool(ThroughColumnsKey))
            // A project of many columns: only those near the axis are read (report #148: a beam read every column, so thousands of
            // beams built in a time growing with the square of the frame). Sorted by the place in their own attributes first, a
            // footprint reaching at most ColumnReach from its point. A few hundred are read whole, as before (NearReads.WholeUpTo).
            foreach (var column in NearReads.Many(m, IfcClass.Column) ? NearReads.Candidates(m, IfcClass.Column, AxisBox(c, ColumnReach)).Where(x => c.Distance(Place.Point(x)) <= ColumnReach) : m.OfClass(IfcClass.Column))
            {
                // A reference (a stored body) has no place or section of a column's own: read as one, a default column at the origin.
                if (StoredBodies.Has(column)) continue;
                var (section, _, height) = Columns.Spec(m, column);
                if (!(height > 0)) continue;
                var z0 = Place.Elevation(m, column) + column.Num("baseOffset");
                if (z0 >= top - 1e-6 || z0 + height <= bottom + 1e-6) continue;
                var at = Place.Point(column);
                var outline = section.Outline();
                if (outline.Count < 3) continue;
                var reach = outline.Max(p => p.Length);
                if (c.Distance(at) > reach + 1e-6) continue;
                if (slope == null) { Inside(c, Place.Placed(outline, at, column.Num("rotation")), hits); continue; }
                var mine = new List<(double In, double Out)>();
                Inside(c, Place.Placed(outline, at, column.Num("rotation")), mine);
                foreach (var (i0, i1) in mine)
                {
                    var (t0, t1) = (slope.TopAt(c.PointAt(i0)), slope.TopAt(c.PointAt(i1)));
                    if (z0 >= Math.Max(t0, t1) - 1e-6 || z0 + height <= Math.Min(t0, t1) - slope.VerticalDepth + 1e-6) continue;
                    hits.Add((i0, i1));
                }
            }
        hits.Sort((x, y) => x.In.CompareTo(y.In));
        var merged = new List<(double In, double Out)>();
        foreach (var h in hits)
        {
            if (h.Out - h.In < 1e-9) continue;
            if (merged.Count > 0 && h.In <= merged[^1].Out + 1e-9) merged[^1] = (merged[^1].In, Math.Max(merged[^1].Out, h.Out));
            else merged.Add(h);
        }
        var (s0, s1) = (0.0, length);
        if (merged.Count > 0 && merged[0].In <= 1e-6) s0 = merged[0].Out;
        if (merged.Count > 0 && merged[^1].Out >= length - 1e-6) s1 = merged[^1].In;
        // A beam of a material that stays out of joins (forum topic 59, a steel girder) runs whole through the columns it passes,
        // as nothing cuts it; it still stops at the faces of those its ends stand in.
        if (!Materials.Joins(m, beam)) merged = [.. merged.Where(h => h.In <= 1e-6 || h.Out >= length - 1e-6)];
        return new BeamSpan(c, s0, Math.Max(s0, s1), merged);
    }

    /// <summary>How far from its point a column's footprint may reach for a beam to find it (m): a column 7 m across.</summary>
    public const double ColumnReach = 5;

    /// <summary>The box in plan round an axis, <paramref name="margin"/> wider all round (an arc's by its rise too), at height 0.</summary>
    static (Vec3 Min, Vec3 Max) AxisBox(PathCurve c, double margin)
    {
        var r = margin + Math.Abs(c.Rise);
        return (new Vec3(Math.Min(c.Start.X, c.End.X) - r, Math.Min(c.Start.Y, c.End.Y) - r, 0), new Vec3(Math.Max(c.Start.X, c.End.X) + r, Math.Max(c.Start.Y, c.End.Y) + r, 0));
    }

    /// <summary>The stations of the axis (between its ends) inside the footprint: exactly on a straight axis, by samples refined to a micron on an arc.</summary>
    static void Inside(PathCurve c, Vec2[] footprint, List<(double In, double Out)> into)
    {
        var length = c.Length;
        if (!c.IsArc)
        {
            var raw = new List<(double, double)>();
            Polygon2.InsideIntervals([footprint], c.Start, c.End, 0, 1, raw);
            foreach (var (t0, t1) in raw) into.Add((t0 * length, t1 * length));
            return;
        }
        var n = Math.Max(1, (int)Math.Ceiling(length / SampleStep));
        bool In(double s) => Polygon2.Contains(footprint, c.PointAt(s));
        // Where the axis crosses the footprint's boundary between two samples, to a micron.
        double Edge(double outside, double inside)
        {
            for (var i = 0; i < 40 && Math.Abs(inside - outside) > 1e-6; i++)
            {
                var mid = (outside + inside) / 2;
                if (In(mid)) inside = mid; else outside = mid;
            }
            return inside;
        }
        var was = In(0);
        var start = was ? 0.0 : double.NaN;
        for (var k = 1; k <= n; k++)
        {
            var s = length * k / n;
            var now = In(s);
            if (now == was) continue;
            if (now) start = Edge(length * (k - 1) / n, s);
            else { into.Add((start, Edge(s, length * (k - 1) / n))); start = double.NaN; }
            was = now;
        }
        if (was && !double.IsNaN(start)) into.Add((start, length));
    }

    public static Entity CreateType(IEdit edit, string? name, Section section, string material = "Reinforced concrete")
    {
        var type = new Entity(edit.NewId(), IfcClass.BeamType,
            string.IsNullOrWhiteSpace(name) ? $"Beam {SizeNames.Of(edit.Model, section)}" : name.Trim(),
            new JsonObject { ["section"] = section.ToJson(), ["material"] = Materials.Ensure(edit, material).Id }, "BEAM");
        edit.Add(type);
        return type;
    }

    public static Entity DefaultType(IEdit edit) => CreateType(edit, null, Section.Rectangle(0.25, 0.4));

    public static (Section Section, string? Material) Spec(IModelView m, Entity beam)
    {
        var type = Place.TypeOf(m, beam.Id);
        return (Section.From(type?.Attrs["section"]) ?? Section.Rectangle(0.25, 0.4), type?.Str("material"));
    }

    /// <summary>
    /// The top of the beam's body at the start of its axis: its storey's top plus its <c>topOffset</c>, raised by its
    /// <see cref="InsertionKey"/> when its heights give its centre or bottom line (docs/plan-slanted-members.md §3.1). A beam
    /// without an insertion: as always, the storey's top plus its offset.
    /// </summary>
    public static double Top(IModelView m, Entity beam) => SlopeOf(m, beam) is { } s ? s.Top
        : beam.Str(InsertionKey) is "center" or "bottom" ? Reference(m, beam) + Raise(beam, Spec(m, beam).Section.Depth) : Reference(m, beam);

    /// <summary>The beam's own end height (decision 3778): the end's top offset, below the level above as <c>topOffset</c> is; absent or equal, a level beam.</summary>
    public const string TopEndKey = "topOffsetEnd";

    /// <summary>Which line of the section the heights give: its top (absent: today's meaning), its centre or its bottom (steel's words).</summary>
    public const string InsertionKey = "insertion";
    public static readonly string[] Insertions = ["top", "center", "bottom"];

    /// <summary>The height <c>topOffset</c> is measured from: the top of the beam's storey (where the level above starts).</summary>
    static double Reference(IModelView m, Entity beam) => Place.Elevation(m, beam) + Place.StoreyHeight(m, beam) + beam.Num("topOffset");

    /// <summary>How far the body's top stands over the line the heights give, for a section <paramref name="depth"/> deep vertically.</summary>
    static double Raise(Entity beam, double depth) => beam.Str(InsertionKey) switch { "center" => depth / 2, "bottom" => depth, _ => 0 };

    /// <summary>Whether the beam holds an end height of its own other than its start's (it may still be refused: an arc).</summary>
    public static bool Sloped(Entity beam) => beam.NumOrNull(TopEndKey) is { } e && Math.Abs(e - beam.Num("topOffset")) > 1e-9;

    /// <summary>
    /// A sloped beam's slope (decision 3778): null for a level beam, and for one whose slope is refused (an arc, said by its
    /// geometry as a problem, <see cref="Refused"/>). Its section stays square to its axis, so its vertical depth is
    /// <c>depth / cos α</c>; its sides stay plumb (no roll).
    /// </summary>
    public static BeamSlope? SlopeOf(IModelView m, Entity beam)
    {
        if (!Sloped(beam) || Refused(beam) != null) return null;
        var c = PathCurve.Of(beam);
        var length = (c.End - c.Start).Length;
        if (length < 1e-3) return null;
        var start = Reference(m, beam);
        var rise = beam.Num(TopEndKey) - beam.Num("topOffset");
        var cos = length / Math.Sqrt(length * length + rise * rise);
        var vertical = Spec(m, beam).Section.Depth / cos;
        return new BeamSlope(c.Start, (c.End - c.Start) * (1 / length), length, start + Raise(beam, vertical), rise / length, cos, vertical);
    }

    /// <summary>
    /// A sloped beam's axis in space (decision 3782): its drawn ends at the heights it was given, on the line of the section
    /// they give (<see cref="InsertionKey"/>); null for a level beam (its axis is its plan's).
    /// </summary>
    public static (Vec3 Start, Vec3 End)? AxisInSpace(IModelView m, Entity beam)
    {
        if (SlopeOf(m, beam) is null) return null;
        var c = PathCurve.Of(beam);
        var z = Place.Elevation(m, beam) + Place.StoreyHeight(m, beam);
        return (c.Start.At(z + beam.Num("topOffset")), c.End.At(z + beam.Num(TopEndKey)));
    }

    /// <summary>Why a beam's end height is not built (it stands level at its start's): an arc, null otherwise.</summary>
    public static string? Refused(Entity beam) =>
        Sloped(beam) && Math.Abs(beam.Num(PathCurve.Key)) > 1e-9 ? "A curved beam cannot slope yet: it is built level at its start's height (its end top is kept)." : null;

    /// <summary>
    /// A footprint in plan as a sloped beam's body over it: its points on the bottom plane, swept up by the vertical depth
    /// (plumb sides and ends, the plan's joins exact; caps tagged bottom and top as a level beam's).
    /// </summary>
    static Solid? SlopedPrism(IReadOnlyList<Vec2> fp, BeamSlope s)
    {
        if (fp.Count < 3) return null;
        var solid = Prism.Extrude(fp.Select(p => p.At(s.TopAt(p) - s.VerticalDepth)).ToList(), null, new Vec3(0, 0, s.VerticalDepth), "beam");
        return solid == null ? null : solid with
        {
            Faces = solid.Faces.Select(f => f.Tag switch { "start" => f with { Tag = "bottom" }, "end" => f with { Tag = "top" }, _ => f }).ToArray(),
        };
    }

    public static JoinWall? Frame(Entity beam, IModelView m)
    {
        var (s, e) = (Joins.Start(beam), Joins.End(beam));
        if ((e - s).Length < 1e-3) return null;
        var w = Spec(m, beam).Section.Width;
        return new JoinWall(s, e, -w / 2, w / 2);
    }

    /// <summary>The body a beam cuts with (a wall's head under it): between the column faces, like the body itself.</summary>
    public static Solid? Envelope(Entity beam, IModelView m) => Envelopes.Get(beam, m, v => SolveEnvelope(beam, v));

    static Solid? SolveEnvelope(Entity beam, IModelView m)
    {
        if (Frame(beam, m) is not { } f) return null;
        var span = SpanOf(m, beam);
        if (span.Empty) return null;
        var left = (f.End - f.Start).Normalized().Perp;
        var depth = Spec(m, beam).Section.Depth;
        var c = span.Curve;
        var (a, b) = (span.Start, span.End);
        IReadOnlyList<Vec2> fp = c.IsArc ? c.Band(_ => span.S0, _ => span.S1, f.YMin, f.YMax) : [a + left * f.YMin, b + left * f.YMin, b + left * f.YMax, a + left * f.YMax];
        // Sloped (decision 3780): the same footprint under the beam's sloped top, so a wall's head under it is cut along the slope.
        if (SlopeOf(m, beam) is { } slope) return SlopedPrism(fp, slope);
        return Prism.ExtrudeFootprint(fp, Top(m, beam) - depth, depth, "beam");
    }

    public static ElementGeometry? Geometry(Entity beam, IModelView m, IServices? services)
    {
        var problems = new List<string>();
        var (section, material) = Spec(m, beam);
        if (Frame(beam, m) is not { } f) return new ElementGeometry([], Diagnostics: ["The beam has no length."]);
        var span = SpanOf(m, beam);
        if (span.Empty) return new ElementGeometry([], Diagnostics: ["The beam lies entirely in columns."]);
        var ends = services?.Get<IPathElements>() is { } paths ? Joins.EndsOf(m, beam, paths, problems) : new (Vec2 Point, EndCut Cut)?[2];
        // An end standing in a column is not joined there: the body stops square at the column's face (decision 225).
        if (span.TrimmedStart) ends[0] = null;
        if (span.TrimmedEnd) ends[1] = null;
        var c = span.Curve;
        var trimmed = span.TrimmedStart || span.TrimmedEnd;
        if (trimmed && !c.IsArc) f = f with { Start = span.Start, End = span.End };
        var (from, to) = c.Ends(ends[0], ends[1], f.YMin, f.YMax);
        if (span.TrimmedStart) from = _ => span.S0;
        if (span.TrimmedEnd) to = _ => span.S1;
        IReadOnlyList<Vec2> fp = c.IsArc ? c.Band(from, to, f.YMin, f.YMax) : Strips.Footprint(f, ends, f.YMin, f.YMax);
        // At LOD 400 the real section (decision 415); every other reader the light one, with the same box.
        var fine = services?.Get<GeometryOptions>()?.Fine == true;
        var (ownOutline, ownHoles) = fine ? section.Real() : (section.Outline(), section.Holes());
        // Flipped, the section is mirrored across the axis (an angle or a channel faces the other way).
        var outline = ownOutline.Select(p => beam.Bool("flipped") ? p with { X = -p.X } : p).ToList();
        // Sloped (decision 3778): an arc stands level with a problem; steel ends, a taper and holes wait for the steel module's 3D ends (S2).
        if (Refused(beam) is { } refused) problems.Add(refused);
        var slope = SlopeOf(m, beam);
        if (slope != null && (beam.Attrs["steelEnds"] is JsonObject || beam.Attrs[Taper.Key] is JsonObject || beam.Attrs["holes"] is JsonArray { Count: > 0 }))
            problems.Add("A sloped beam's steel ends, taper and holes are not built yet: the beam is built without them.");
        Solid? solid;
        if (slope != null && section.IsProfile)
        {
            // A steel profile along the slope (no roll): its section square to the axis is the plumb section stretched by 1 / cos α,
            // swept along the 3D axis between plumb ends, its web upright, its top on the sloped top.
            var u = (f.End - f.Start).Normalized();
            var side = new Vec3(-u.Y, u.X, 0);
            var run = (f.End - f.Start).Length;
            var origin = f.Start.At(slope.TopAt(f.Start) - slope.VerticalDepth / 2);
            Vec3 At(Vec2 p) => origin + side * (beam.Bool("flipped") ? -p.X : p.X) + new Vec3(0, 0, p.Y / slope.Cos);
            var holes = ownHoles.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList();
            solid = Prism.Extrude(ownOutline.Select(At).ToList(), holes, new Vec3(u.X * run, u.Y * run, slope.Rise * run), "beam");
        }
        else if (slope != null) solid = SlopedPrism(fp, slope);
        else if (section.IsProfile && c.IsArc)
        {
            // A steel profile swept along the arc, its web upright.
            var mid = Top(m, beam) - section.Depth / 2;
            var (s0, s1) = (from(0), to(0));
            var rings = c.Stations(s0, s1).Select(st =>
            {
                var (at, side) = (c.PointAt(st), c.TangentAt(st).Perp);
                return (IReadOnlyList<Vec3>)outline.Select(p => new Vec3(at.X + side.X * p.X, at.Y + side.Y * p.X, mid + p.Y)).ToList();
            }).ToList();
            solid = Lofts.Rings(rings, "beam");
        }
        else if (section.IsProfile)
        {
            // A steel profile runs along the axis, its web upright, its top at the beam's top.
            var u = (f.End - f.Start).Normalized();
            var side = new Vec3(-u.Y, u.X, 0);
            var mid = Top(m, beam) - section.Depth / 2;
            Vec3 At(Vec2 p) => new Vec3(f.Start.X, f.Start.Y, mid) + side * (beam.Bool("flipped") ? -p.X : p.X) + new Vec3(0, 0, p.Y);
            var ring = ownOutline.Select(At).ToList();
            // A hollow section's inside runs through it (decision 268).
            var holes = ownHoles.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList();
            solid = Prism.Extrude(ring, holes, new Vec3(u.X, u.Y, 0) * (f.End - f.Start).Length, "beam");
        }
        else solid = Prism.ExtrudeFootprint(fp, Top(m, beam) - section.Depth, section.Depth, "beam");
        if (solid == null) return new ElementGeometry([], Diagnostics: ["The beam has no section."]);
        var parts = CutPriorities.Apply(beam, m, services, [new GeometryPart(beam.Name, Materials.ColorOf(m, material), solid, material, "body")], problems);
        // The walls' and floors' layers reaching into it and set to cut (forum topic 89).
        parts = LayerExtentCuts.Apply(beam, m, services, parts, problems);
        // Snaps on the axis's ends (the column centres) and, trimmed, on the faces it stops at.
        IReadOnlyList<Vec2> snaps = trimmed ? [c.Start, c.End, span.Start, span.End] : [c.Start, c.End];
        return new ElementGeometry(parts, [new PlanItem("outline", true, fp)], snaps, problems.Count > 0 ? problems : null) { FineShape = section.HasRealShape };
    }

    /// <summary>The beam's quantities over its clear length: the span between the column faces less the columns it passes through.</summary>
    public static IEnumerable<QuantitySet> Quantities(Entity beam, ElementGeometry? g, IModelView m)
    {
        if (g == null || g.Parts.Count == 0) yield break;
        var section = Spec(m, beam).Section;
        var length = SpanOf(m, beam).ClearLength;
        // Sloped (decision 3781): the true clear length along the axis; with plumb ends the body holds exactly area × that length.
        if (SlopeOf(m, beam) is { } slope) length = slope.True(length);
        var net = g.Parts.Sum(p => Measure.Volume(p.Solid)) * section.RealRatio;
        yield return new QuantitySet("Qto_BeamBaseQuantities",
        [
            new("Length", length, "LENGTH"),
            new("CrossSectionArea", section.Area, "AREA", "Cross section"),
            new("GrossVolume", section.Area * length, "VOLUME", "Gross volume"),
            new("NetVolume", net, "VOLUME", "Net volume"),
        ]);
    }
}

/// <summary>
/// Straight beams and columns as IFC's swept solids with their parametric profile (decision 416): what the steel module's ends do not
/// already write (<see cref="IIfcSweptBodies"/>); the export keeps its B-rep where this is not the element's body (cut by the cut
/// order, mitred at a join).
/// </summary>
sealed class FrameIfcBodies : IIfcSweptBodies
{
    public IfcSweptBody? BodyOf(IModelView m, Entity e) => BodyOf(m, null, e);

    /// <summary>
    /// With the services, a column's attached ends: under planes, the sweep from its lowest corner to its highest clipped by
    /// each plane (IfcBooleanClippingResult of IfcHalfSpaceSolid); on the boolean path, or cut by the cut order besides, null (the
    /// B-rep it is).
    /// </summary>
    public IfcSweptBody? BodyOf(IModelView m, IServices? services, Entity e)
    {
        if (services != null && e.Class == IfcClass.Column && e.Attrs["at"] is not null && !StoredBodies.Has(e) && e.Attrs["steelEnds"] is not JsonObject && Columns.Layers(m, e).Count == 0 && ColumnHeads.Of(m, e) == null
            && Columns.Built(m, e, services) is { Shaped: true } built)
            return Clipped(m, services, e, built);
        if (e.Class is not (IfcClass.Column or IfcClass.Beam) || StoredBodies.Has(e) || e.Attrs["steelEnds"] is JsonObject) return null;
        // A column with a capital or a drop panel (decision 1019): its body is its parts, written as they are built.
        if (e.Class == IfcClass.Column && ColumnHeads.Of(m, e) != null) return null;
        if (e.Class == IfcClass.Column)
        {
            // With finish layers (decision 719) its body is several solids, written as they are built.
            if (e.Attrs["at"] is null || Columns.Layers(m, e).Count > 0) return null;
            var (section, _, height) = Columns.Spec(m, e);
            if (!(height > 0)) return null;
            var at = Place.Point(e);
            var r = e.Num("rotation") * Math.PI / 180;
            return new IfcSweptBody(section.Sweep(m, at.At(Place.Elevation(m, e) + e.Num("baseOffset")), new Vec3(Math.Cos(r), Math.Sin(r), 0), Vec3.UnitZ, height, false), [], []);
        }
        if (e.Attrs["start"] is null || Beams.Frame(e, m) is null) return null;
        var span = Beams.SpanOf(m, e);
        if (span.Curve.IsArc || span.Empty) return null;
        var (beamSection, _) = Beams.Spec(m, e);
        if (Beams.SlopeOf(m, e) is { } slope) return services != null ? Sloped(m, services, e, span, beamSection, slope) : null;
        var u = (span.End - span.Start).Normalized();
        var origin = span.Start.At(Beams.Top(m, e) - beamSection.Depth / 2);
        return new IfcSweptBody(beamSection.Sweep(m, origin, new Vec3(-u.Y, u.X, 0), new Vec3(u.X, u.Y, 0), (span.End - span.Start).Length, e.Bool("flipped")), [], []);
    }

    /// <summary>
    /// A sloped beam (decision 3782): its type's section, square to the 3D axis, swept along it from a little before its
    /// start to a little past its end, clipped by the two plumb planes its body ends on. Only when that is its body (not
    /// mitred at a join, nor cut by the cut order): the volume of what the views draw is the sweep's; else its B-rep.
    /// </summary>
    static IfcSweptBody? Sloped(IModelView m, IServices services, Entity e, BeamSpan span, Section section, BeamSlope slope)
    {
        if (Beams.Geometry(e, m, services) is not { Parts.Count: 1 } g) return null;
        var (a, b) = (span.Start, span.End);
        var run = (b - a).Length;
        var u = (b - a) * (1 / run);
        var axis = new Vec3(u.X * slope.Cos, u.Y * slope.Cos, slope.Rise * slope.Cos);
        var length = slope.True(run);
        var area = Math.Abs(Polygon2.SignedArea(section.Outline())) - section.Holes().Sum(h => Math.Abs(Polygon2.SignedArea(h)));
        if (Math.Abs(length * area - Measure.Volume(g.Parts[0].Solid)) > Math.Max(1e-9, length * area * 1e-6)) return null;
        // And its box: a mitre keeps the volume of the beam to its axis's end, not its box.
        var w = section.Width / 2;
        var left = new Vec2(-u.Y, u.X);
        var corners = new[] { a + left * w, a - left * w, b + left * w, b - left * w }.SelectMany(p => new[] { p.At(slope.TopAt(p)), p.At(slope.TopAt(p) - slope.VerticalDepth) }).ToList();
        if (Measure.Bounds(g.Parts[0].Solid) is not { } box) return null;
        const double Tol = 1e-6;
        if (Math.Abs(corners.Min(p => p.X) - box.Min.X) > Tol || Math.Abs(corners.Max(p => p.X) - box.Max.X) > Tol || Math.Abs(corners.Min(p => p.Y) - box.Min.Y) > Tol
            || Math.Abs(corners.Max(p => p.Y) - box.Max.Y) > Tol || Math.Abs(corners.Min(p => p.Z) - box.Min.Z) > Tol || Math.Abs(corners.Max(p => p.Z) - box.Max.Z) > Tol) return null;
        // The section square to the axis reaches depth/2 · sin α past a plumb end either way: swept that much longer at both ends.
        var over = section.Depth * Math.Abs(slope.Rise) * slope.Cos;
        var mid = a.At(slope.TopAt(a) - slope.VerticalDepth / 2);
        var origin = mid - axis * over;
        var plan = new Vec3(u.X, u.Y, 0);
        IfcClip[] clips = [new(a.At(slope.TopAt(a)), plan * -1), new(b.At(slope.TopAt(b)), plan)];
        return new IfcSweptBody(section.Sweep(m, origin, new Vec3(-u.Y, u.X, 0), axis, length + 2 * over, e.Bool("flipped")), clips, []);
    }

    static IfcSweptBody? Clipped(IModelView m, IServices services, Entity e, BuiltColumn b)
    {
        if (b.Top.Boolean || b.Bottom.Boolean) return null;
        var (outer, holes) = ColumnEnds.Rings(e, b.Section);
        // Only when nothing else cut it: the body the views draw is the clipped sweep.
        var problems = new List<string>();
        if (ColumnEnds.Body(b, outer, holes, services, problems) is not { } own || Columns.Geometry(e, m, services) is not { Parts.Count: 1 } g) return null;
        if (Math.Abs(Measure.Volume(own) - Measure.Volume(g.Parts[0].Solid)) > Math.Max(1e-9, Measure.Volume(own) * 1e-6)) return null;
        // A plane cuts unless it is level (the sweep's own end then lies on it).
        static bool Level(ColumnPlane q) => Math.Abs(q.Bx) < 1e-12 && Math.Abs(q.By) < 1e-12;
        double Extreme(ColumnEnd x, bool top)
        {
            if (!x.Shaped) return x.Axis;
            var zs = outer.Select(p => x.Planes.Count == 1 ? x.Planes[0].Z(p) : x.Reach);
            return top ? zs.Max() : zs.Min();
        }
        var (z0, z1) = (Extreme(b.Bottom, false), Extreme(b.Top, true));
        if (!(z1 - z0 > 1e-6)) return null;
        var clips = new List<IfcClip>();
        var at = Place.Point(e);
        foreach (var (x, top) in new[] { (b.Top, true), (b.Bottom, false) })
            foreach (var q in x.Planes)
                if (x.Planes.Count > 1 || !Level(q)) clips.Add(new IfcClip(at.At(q.Z(at)), q.Normal(top)));
        var r = e.Num("rotation") * Math.PI / 180;
        return new IfcSweptBody(b.Section.Sweep(m, at.At(z0), new Vec3(Math.Cos(r), Math.Sin(r), 0), Vec3.UnitZ, z1 - z0, false), clips, []);
    }
}

/// <summary>A sloped beam's axis in IFC (decision 3782): a Curve3D through its two ends on its reference line.</summary>
sealed class BeamIfcAxes : IIfcAxes
{
    public IReadOnlyList<Vec3>? AxisOf(IModelView m, Entity e) => e.Class == IfcClass.Beam && Beams.AxisInSpace(m, e) is var (a, b) ? [a, b] : null;
}
