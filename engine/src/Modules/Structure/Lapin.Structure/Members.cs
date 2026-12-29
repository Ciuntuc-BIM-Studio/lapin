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
        return (section, type?.Str("material"), Height(m, column, type));
    }

    /// <summary>
    /// Where a column's top stands from the top of its level (where the level above starts), as a beam's top offset is measured
    /// (in-app report #391); absent: the column keeps its height (its own, its type's, its storey's) from its base.
    /// </summary>
    public const string TopOffsetKey = "topOffset";

    /// <summary>The least a column's top offset may leave it (m).</summary>
    public const double MinHeight = 0.01;

    /// <summary>
    /// A column's drawn height: with a <see cref="TopOffsetKey"/>, from its base to the top of its level plus the offset (when that
    /// leaves it at least <see cref="MinHeight"/>; else, as without one, its own height, its type's or its storey's).
    /// </summary>
    public static double Height(IModelView m, Entity column, Entity? type) =>
        TopHeight(m, column) is { } h && h >= MinHeight ? h : column.NumOrNull("height") ?? type?.NumOrNull("height") ?? Place.StoreyHeight(m, column);

    /// <summary>The height a column's top offset asks for (null without one): the top of its level plus the offset, less its base offset.</summary>
    public static double? TopHeight(IModelView m, Entity column) =>
        column.NumOrNull(TopOffsetKey) is { } t ? Place.StoreyHeight(m, column) + t - column.Num("baseOffset") : null;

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
        var placed = Place.Placed(outline, Place.Point(column), column.Num("rotation"));
        // A leaning column (S3) cuts with its tilted body as drawn: its own ends (level or square), never as attached.
        if (ColumnLean.Of(m, column) is { } tilt)
            return ColumnEnds.Body(ColumnEnds.Of(m, column, null), Polygon2.EnsureCcw(placed.ToList()), [], null, []) is { } own ? tilt.World(own) : null;
        return Prism.ExtrudeFootprint(placed, z, height, "column");
    }

    /// <summary>The finish layers its type lays round it (decision 719); none for a column placed by an IFC or without a type.</summary>
    public static IReadOnlyList<WrapLayer> Layers(IModelView m, Entity column) =>
        column.Attrs["at"] is null || StoredBodies.Has(column) ? [] : ColumnLayers.Read(Place.TypeOf(m, column.Id));

    public static ElementGeometry? Geometry(Entity column, IModelView m, IServices? services)
    {
        var (section, material, _) = Spec(m, column);
        var built = Built(m, column, services);
        // A leaning column (docs/plan-slanted-members.md S3): built plumb, its ends as they are, and carried onto its tilted axis.
        if (ColumnLean.Of(m, column) is { } tilt) return Leaning(column, m, services, built, tilt);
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
        if (TopHeight(m, column) is { } asked && asked < MinHeight)
            problems.Add("The column's top offset puts its top at or under its base: it keeps its height.");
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

    /// <summary>
    /// A leaning column (decision 3779, S3): the plumb column's body between its ends as built (level, square, or attached, all
    /// worked out in its plumb space) carried by its tilt; cut by the cut order as any column. In plan its level cut at its
    /// base and the lean arrow from its base point towards its top's.
    /// </summary>
    static ElementGeometry Leaning(Entity column, IModelView m, IServices? services, BuiltColumn built, ColumnTilt tilt)
    {
        var problems = new List<string>(built.Problems);
        var fine = services?.Get<GeometryOptions>()?.Fine == true;
        var (outer, holes) = ColumnEnds.Rings(column, built.Section, fine);
        if (ColumnEnds.Body(built, outer, holes, services, problems) is not { } plumb)
            return new ElementGeometry([], Diagnostics: [.. problems, "The column has no height."]);
        var solid = tilt.World(plumb);
        var own = new List<GeometryPart> { new(column.Name, Materials.ColorOf(m, built.Material), solid, built.Material, "body") };
        var parts = CutPriorities.Apply(column, m, services, own, problems);
        parts = LayerExtentCuts.Apply(column, m, services, parts, problems);
        var footprint = tilt.CutAt(Place.Placed(built.Section.Outline(), Place.Point(column), column.Num("rotation")), built.Base);
        var plan = new List<PlanItem> { new("cut", true, footprint) };
        plan.AddRange(ColumnLean.Arrow(tilt, built.Base + built.Height - tilt.Z0));
        var top = tilt.AxisAt(built.Base + built.Height).Xy;
        return new ElementGeometry(parts, plan, [Place.Point(column), top], problems.Count > 0 ? problems : null) { FineShape = built.Section.HasRealShape };
    }

    static ElementGeometry Finish(Entity column, IModelView m, IServices? services, Section section, string? material, Solid solid, List<string> problems, ColumnHead? head = null, double? top = null)
    {
        // A lean stage 3 does not build (a capital, finish layers, steel ends): said, the column standing plumb.
        if (ColumnLean.Refused(m, column) is { } refused) problems.Add(refused);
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
        // A leaning column (decision 3781): its true length along the axis; its body holds area × that length, its ends level or square.
        if (ColumnLean.Of(m, column) is { } tilt) height /= tilt.Cos;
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
            // A leaning column (S3) reaches farther from its point by its lean's run, worked out from its attributes for it alone.
            foreach (var column in NearReads.Many(m, IfcClass.Column) ? NearReads.Candidates(m, IfcClass.Column, AxisBox(c, ColumnReach)).Where(x => c.Distance(Place.Point(x)) <= ColumnReach + ColumnLean.Reach(m, x)) : m.OfClass(IfcClass.Column))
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
                var footprint = Place.Placed(outline, at, column.Num("rotation"));
                // A leaning column (decision 3780, S3): its level cut at the beam's centre line where the beam meets it.
                if (ColumnLean.Of(m, column) is { } tilt)
                {
                    var mid = slope == null ? (top + bottom) / 2 : slope.TopAt(at) - slope.VerticalDepth / 2;
                    if (slope != null) mid = slope.TopAt(tilt.AxisAt(mid).Xy) - slope.VerticalDepth / 2;
                    footprint = tilt.CutAt(footprint, mid);
                    at = tilt.AxisAt(mid).Xy;
                    reach /= tilt.Cos;
                }
                if (c.Distance(at) > reach + 1e-6) continue;
                if (slope == null) { Inside(c, footprint, hits); continue; }
                var mine = new List<(double In, double Out)>();
                Inside(c, footprint, mine);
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

    // ---------------------------------------------------------------- a sloped beam's end cuts (docs/plan-slanted-members.md S2)

    /// <summary>How a sloped beam's free end is cut (decision 3780): plumb (absent, a vertical plane, what a plan join gives), square to its axis, or level.</summary>
    public const string StartCutKey = "startCut", EndCutKey = "endCut";
    public static readonly string[] EndCuts = ["plumb", "square", "level"];

    /// <summary>The cut asked for at an end (0 the start, 1 the end): its own, plumb when none or not one of <see cref="EndCuts"/>.</summary>
    public static string CutAt(Entity beam, int end) => beam.Str(end == 0 ? StartCutKey : EndCutKey) is { } c && c is "square" or "level" ? c : "plumb";

    /// <summary>
    /// A sloped beam's own end plane at a free end: the plane through the end's point on its reference line (its top unless
    /// <see cref="InsertionKey"/> says otherwise, so the heights given are where it is cut), <see cref="Keep"/> pointing into the
    /// beam; <see cref="Reach"/> how far in plan its body runs past the plumb end before the plane takes it off.
    /// </summary>
    public sealed record EndPlane(string Cut, Vec3 Point, Vec3 Keep, double Reach);

    /// <summary>
    /// The planes a sloped beam's ends are cut by (decision 3780, S2): null at a plumb end, at one a join or a column takes (a
    /// join's cut wins, a column's face stops it), and at a level end on a slope so shallow its body would run past half its run
    /// (said in <paramref name="problems"/>, built plumb).
    /// </summary>
    public static (EndPlane? Start, EndPlane? End) EndPlanes(IModelView m, Entity beam, BeamSlope slope, BeamSpan span, bool[]? joined = null, List<string>? problems = null)
    {
        joined ??= Joins.JoinedEnds(m, beam);
        var raise = Raise(beam, slope.VerticalDepth);
        var axis = new Vec3(slope.U.X, slope.U.Y, slope.Rise).Normalized();
        EndPlane? One(int end)
        {
            var cut = CutAt(beam, end);
            if (cut == "plumb" || joined[end] || (end == 0 ? span.TrimmedStart : span.TrimmedEnd)) return null;
            var p = end == 0 ? span.Start : span.End;
            var at = p.At(slope.TopAt(p) - raise);
            if (cut == "square")
                return new EndPlane(cut, at, end == 0 ? axis : -axis, slope.VerticalDepth * Math.Abs(slope.Rise) + 0.05);
            var reach = slope.VerticalDepth / Math.Abs(slope.Rise);
            if (reach > slope.PlanLength / 2)
            {
                problems?.Add($"A level {(end == 0 ? "start" : "end")} on a slope this shallow ({Math.Round(Math.Abs(slope.Degrees), 2)}°) would run {Math.Round(reach, 2)} m past it: it is cut plumb.");
                return null;
            }
            var up = new Vec3(0, 0, Math.Sign(slope.Rise));
            return new EndPlane(cut, at, end == 0 ? up : -up, reach + 0.05);
        }
        return (One(0), One(1));
    }

    /// <summary>
    /// How far a sloped beam's centre line runs past each plumb end before its end plane meets it (plan metres, positive
    /// outward): what its clear length gains, so a prism of its section between the two planes holds area × the true length.
    /// </summary>
    public static (double Start, double End) CutShifts(BeamSlope slope, BeamSpan span, (EndPlane? Start, EndPlane? End) planes)
    {
        var dir = new Vec3(slope.U.X, slope.U.Y, slope.Rise);
        double Shift(EndPlane? pl, Vec2 p, double outward)
        {
            if (pl == null) return 0;
            var o = p.At(slope.TopAt(p) - slope.VerticalDepth / 2);
            var den = Vec3.Dot(dir, pl.Keep);
            return Math.Abs(den) < 1e-12 ? 0 : outward * Vec3.Dot(pl.Point - o, pl.Keep) / den;
        }
        return (Shift(planes.Start, span.Start, -1), Shift(planes.End, span.End, 1));
    }

    /// <summary>
    /// A sloped beam's body over a footprint whose free ends were run on past the plumb ends, cut by its end planes (the sides
    /// plumb: their faces convex, clipped exactly); caps tagged bottom and top, the end planes' faces "cut".
    /// </summary>
    static Solid? SlopedClipped(IReadOnlyList<Vec2> fp, BeamSlope s, (EndPlane? Start, EndPlane? End) planes)
    {
        if (planes.Start == null && planes.End == null) return SlopedPrism(fp, s);
        if (fp.Count < 3) return null;
        var keep = new List<(Vec3, Vec3)>();
        if (planes.Start is { } a) keep.Add((a.Point, a.Keep));
        if (planes.End is { } b) keep.Add((b.Point, b.Keep));
        var solid = Prism.ExtrudeClipped(fp.Select(p => p.At(s.TopAt(p) - s.VerticalDepth)).ToList(), new Vec3(0, 0, s.VerticalDepth), keep, "beam");
        return solid == null ? null : solid with
        {
            Faces = solid.Faces.Select(f => f.Tag switch { "start" => f with { Tag = "bottom" }, "end" => f with { Tag = "top" }, _ => f }).ToArray(),
        };
    }

    /// <summary>A frame run on past its free ends by the planes' reach, so the planes find the body to cut.</summary>
    static JoinWall Lengthened(JoinWall f, (EndPlane? Start, EndPlane? End) planes)
    {
        var u = (f.End - f.Start).Normalized();
        return f with { Start = f.Start - u * (planes.Start?.Reach ?? 0), End = f.End + u * (planes.End?.Reach ?? 0) };
    }

    /// <summary>
    /// A joined beam's end planes (in-app report #391): plumb, through each end line of its plan footprint (a join's cut, a mitre's
    /// bisector; square where it is free), keeping the side towards the beam; reach: how far past the axis's end the cut runs, and a little more.
    /// </summary>
    static (EndPlane Start, EndPlane End) JoinPlanes(IReadOnlyList<Vec2> fp, (Vec2 Point, EndCut Cut)?[] ends, Vec2 u, double z)
    {
        EndPlane One(Vec2 a, Vec2 b, double sign, EndCut? c)
        {
            var e = (b - a).Normalized();
            var n = new Vec2(-e.Y, e.X);
            if (Vec2.Dot(n, u) * sign < 0) n = -n;
            return new EndPlane("join", a.At(z), new Vec3(n.X, n.Y, 0), Math.Max(0, Math.Max(c?.Left ?? 0, c?.Right ?? 0)) + 0.05);
        }
        return (One(fp[3], fp[0], 1, ends[0]?.Cut), One(fp[1], fp[2], -1, ends[1]?.Cut));
    }

    /// <summary>A solid less the side of each plane its keep normal points away from, by the boolean library (a steel profile's ends, not convex).</summary>
    static Solid? CutByPlanes(Solid solid, (EndPlane? Start, EndPlane? End) planes, IServices? services, List<string> problems)
    {
        if (planes.Start == null && planes.End == null) return solid;
        if (services?.Get<ISolidBooleans>() is not { } booleans || Measure.Bounds(solid) is not { } box)
        {
            problems.Add("A sloped steel beam's square or level ends need the boolean library (manifold), missing here: its ends are plumb.");
            return solid;
        }
        var size = (box.Max - box.Min).Length + 1;
        var mid = (box.Min + box.Max) * 0.5;
        var cutters = new List<Solid>();
        foreach (var pl in new[] { planes.Start, planes.End })
        {
            if (pl == null) continue;
            IReadOnlyList<Vec3> ring = [mid + new Vec3(-size, -size, -size), mid + new Vec3(size, -size, -size), mid + new Vec3(size, size, -size), mid + new Vec3(-size, size, -size)];
            if (Prism.ExtrudeClipped(ring, new Vec3(0, 0, 2 * size), [(pl.Point, -pl.Keep)], "cut") is { } c) cutters.Add(c);
        }
        try { return booleans.Difference(solid, cutters, solid.Tag) ?? solid; }
        catch (InvalidOperationException ex) { problems.Add($"A sloped steel beam's ends could not be cut ({ex.Message}): they are plumb."); return solid; }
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
        // Sloped (decision 3780): the same footprint under the beam's sloped top, so a wall's head under it is cut along the slope;
        // its free ends cut square or level as its body is (S2).
        if (SlopeOf(m, beam) is { } slope)
        {
            var planes = EndPlanes(m, beam, slope, span);
            var u = (b - a).Normalized();
            var (a2, b2) = (a - u * (planes.Start?.Reach ?? 0), b + u * (planes.End?.Reach ?? 0));
            return SlopedClipped([a2 + left * f.YMin, b2 + left * f.YMin, b2 + left * f.YMax, a2 + left * f.YMax], slope, planes);
        }
        IReadOnlyList<Vec2> fp = c.IsArc ? c.Band(_ => span.S0, _ => span.S1, f.YMin, f.YMax) : [a + left * f.YMin, b + left * f.YMin, b + left * f.YMax, a + left * f.YMax];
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
        // Sloped (decision 3778): an arc stands level with a problem; a taper waits for a later stage (S8). Steel ends and holes are
        // the steel module's, read on the sloped axis (S2).
        if (Refused(beam) is { } refused) problems.Add(refused);
        var slope = SlopeOf(m, beam);
        if (slope != null && beam.Attrs[Taper.Key] is JsonObject)
            problems.Add("A sloped beam's taper is not built yet: the beam is built without it.");
        // Its free ends cut square or level (decision 3780, S2): a join's cut and a column's face win, so only free ends are cut.
        var planes = slope != null ? EndPlanes(m, beam, slope, span, [ends[0] != null || Joins.JoinedEnds(m, beam)[0], ends[1] != null || Joins.JoinedEnds(m, beam)[1]], problems) : default;
        Solid? solid;
        // A steel profile's joined ends (in-app report #391): the join's cut (a mitre, a butt, a T) as a plumb plane through the end
        // of its plan footprint, the profile run on past it and cut there, as a rectangle's footprint is cut.
        var joinedProfile = section.IsProfile && !c.IsArc && (ends[0] != null || ends[1] != null);
        if (slope != null && joinedProfile && services?.Get<ISolidBooleans>() != null)
        {
            var (js, je) = JoinPlanes(fp, ends, (f.End - f.Start).Normalized(), Top(m, beam));
            planes = (planes.Start ?? (ends[0] != null ? js : null), planes.End ?? (ends[1] != null ? je : null));
        }
        if (slope != null && section.IsProfile)
        {
            // A steel profile along the slope (no roll): its section square to the axis is the plumb section stretched by 1 / cos α,
            // swept along the 3D axis between plumb ends, its web upright, its top on the sloped top; its own end cuts taken off after.
            var g = Lengthened(f, planes);
            var u = (g.End - g.Start).Normalized();
            var side = new Vec3(-u.Y, u.X, 0);
            var run = (g.End - g.Start).Length;
            var origin = g.Start.At(slope.TopAt(g.Start) - slope.VerticalDepth / 2);
            Vec3 At(Vec2 p) => origin + side * (beam.Bool("flipped") ? -p.X : p.X) + new Vec3(0, 0, p.Y / slope.Cos);
            var holes = ownHoles.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList();
            solid = Prism.Extrude(ownOutline.Select(At).ToList(), holes, new Vec3(u.X * run, u.Y * run, slope.Rise * run), "beam");
            if (solid != null) solid = CutByPlanes(solid, planes, services, problems);
        }
        else if (slope != null) solid = planes is (null, null) ? SlopedPrism(fp, slope) : SlopedClipped(Strips.Footprint(Lengthened(f, planes), ends, f.YMin, f.YMax), slope, planes);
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
            // The profile swept along the axis from s0 to s1 (metres from the axis's start).
            (List<Vec3> Ring, List<IReadOnlyList<Vec3>> Holes, Vec3 Run) Sweep(double s0, double s1)
            {
                var o = f.Start + u * s0;
                Vec3 At(Vec2 p) => new Vec3(o.X, o.Y, mid) + side * (beam.Bool("flipped") ? -p.X : p.X) + new Vec3(0, 0, p.Y);
                // A hollow section's inside runs through it (decision 268).
                return (ownOutline.Select(At).ToList(), ownHoles.Select(h => (IReadOnlyList<Vec3>)h.Select(At).ToList()).ToList(), new Vec3(u.X, u.Y, 0) * (s1 - s0));
            }
            var length = (f.End - f.Start).Length;
            var hollow = ownHoles.Count > 0;
            if (joinedProfile && hollow && services?.Get<ISolidBooleans>() == null)
                problems.Add("A hollow steel beam's joined ends need the boolean library (manifold), missing here: they are square.");
            if (joinedProfile && (!hollow || services?.Get<ISolidBooleans>() != null))
            {
                // Joined, it runs a little past its footprint at both ends and is cut on the footprint's end lines.
                var (ring, holes, run) = Sweep(fp.Min(p => Vec2.Dot(p - f.Start, u)) - 0.05, fp.Max(p => Vec2.Dot(p - f.Start, u)) + 0.05);
                var (js, je) = JoinPlanes(fp, ends, u, mid);
                solid = hollow ? Prism.Extrude(ring, holes, run, "beam") is { } whole ? CutByPlanes(whole, (js, je), services, problems) : null
                    : Prism.ExtrudeClipped(ring, run, [(js.Point, js.Keep), (je.Point, je.Keep)], "beam");
            }
            else
            {
                var (ring, holes, run) = Sweep(0, length);
                solid = Prism.Extrude(ring, holes, run, "beam");
            }
        }
        else solid = Prism.ExtrudeFootprint(fp, Top(m, beam) - section.Depth, section.Depth, "beam");
        if (solid == null) return new ElementGeometry([], Diagnostics: ["The beam has no section."]);
        var parts = CutPriorities.Apply(beam, m, services, [new GeometryPart(beam.Name, Materials.ColorOf(m, material), solid, material, "body")], problems);
        // The walls' and floors' layers reaching into it and set to cut (forum topic 89).
        parts = LayerExtentCuts.Apply(beam, m, services, parts, problems);
        // Snaps on the axis's ends (the column centres) and, trimmed, on the faces it stops at.
        IReadOnlyList<Vec2> snaps = trimmed ? [c.Start, c.End, span.Start, span.End] : [c.Start, c.End];
        // Cut square or level, its outline in plan is the body's (a level end runs on past its point).
        IReadOnlyList<Vec2> outlineInPlan = planes is (null, null) ? fp : Polygon2.ConvexHull(solid.Vertices.Select(v => v.Xy));
        return new ElementGeometry(parts, [new PlanItem("outline", true, outlineInPlan)], snaps, problems.Count > 0 ? problems : null) { FineShape = section.HasRealShape };
    }

    /// <summary>
    /// A sloped beam's body as built with no join, column or cut order (decision 3782, S2): its section's box over its span cut by its
    /// own end planes, what its IFC sweep is checked against (its volume and its box).
    /// </summary>
    public static Solid? IdealSloped(IModelView m, Entity beam, BeamSlope slope, BeamSpan span, (EndPlane? Start, EndPlane? End) planes)
    {
        if (Frame(beam, m) is not { } f) return null;
        var g = Lengthened(f with { Start = span.Start, End = span.End }, planes);
        var left = (g.End - g.Start).Normalized().Perp;
        return SlopedClipped([g.Start + left * f.YMin, g.End + left * f.YMin, g.End + left * f.YMax, g.Start + left * f.YMax], slope, planes);
    }

    /// <summary>The beam's quantities over its clear length: the span between the column faces less the columns it passes through.</summary>
    public static IEnumerable<QuantitySet> Quantities(Entity beam, ElementGeometry? g, IModelView m)
    {
        if (g == null || g.Parts.Count == 0) yield break;
        var section = Spec(m, beam).Section;
        var length = SpanOf(m, beam).ClearLength;
        // Sloped (decision 3781): the true clear length along the axis; with plumb ends the body holds exactly area × that length,
        // and with square or level ends (S2) the centre line's length between the end planes does.
        if (SlopeOf(m, beam) is { } slope)
        {
            var span = SpanOf(m, beam);
            var (s0, s1) = CutShifts(slope, span, EndPlanes(m, beam, slope, span));
            length = slope.True(length + s0 + s1);
        }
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
        // A leaning column (decision 3782, S3): its section swept along the tilted axis, clipped by its ends' planes.
        if (e.Class == IfcClass.Column && ColumnLean.Of(m, e) is { } tilt) return services != null ? Leaning(m, services, e, tilt) : null;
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
    /// start to a little past its end, clipped by the two planes its body ends on (plumb, or its own square or level cut, S2). Only when that is its body (not
    /// mitred at a join, nor cut by the cut order): the volume of what the views draw is the sweep's; else its B-rep.
    /// </summary>
    static IfcSweptBody? Sloped(IModelView m, IServices services, Entity e, BeamSpan span, Section section, BeamSlope slope)
    {
        if (Beams.Geometry(e, m, services) is not { Parts.Count: 1 } g) return null;
        var (a, b) = (span.Start, span.End);
        var run = (b - a).Length;
        var u = (b - a) * (1 / run);
        var axis = new Vec3(u.X * slope.Cos, u.Y * slope.Cos, slope.Rise * slope.Cos);
        // Its own end planes (S2): square or level at a free end, else the plumb plane it ends on.
        var planes = Beams.EndPlanes(m, e, slope, span);
        var (s0, s1) = Beams.CutShifts(slope, span, planes);
        var length = slope.True(run + s0 + s1);
        var area = Math.Abs(Polygon2.SignedArea(section.Outline())) - section.Holes().Sum(h => Math.Abs(Polygon2.SignedArea(h)));
        if (Math.Abs(length * area - Measure.Volume(g.Parts[0].Solid)) > Math.Max(1e-9, length * area * 1e-6)) return null;
        // And its box: a mitre keeps the volume of the beam to its axis's end, not its box.
        if (Beams.IdealSloped(m, e, slope, span, planes) is not { } ideal || Measure.Bounds(ideal) is not { } want || Measure.Bounds(g.Parts[0].Solid) is not { } box) return null;
        const double Tol = 1e-6;
        if ((want.Min - box.Min).Length > Tol * 2 || (want.Max - box.Max).Length > Tol * 2) return null;
        // The sweep runs from before the farthest point of the body behind its start to past the farthest beyond its end.
        var mid = a.At(slope.TopAt(a) - slope.VerticalDepth / 2);
        var along = ideal.Vertices.Select(v => Vec3.Dot(v - mid, axis)).ToList();
        var back = Math.Max(0, -along.Min()) + 1e-3;
        var total = along.Max() + back + 1e-3;
        var plan = new Vec3(u.X, u.Y, 0);
        IfcClip Clip(Beams.EndPlane? pl, Vec2 p, Vec3 outward) => pl is { } x ? new IfcClip(x.Point, x.Keep * -1) : new IfcClip(p.At(slope.TopAt(p)), outward);
        IfcClip[] clips = [Clip(planes.Start, a, plan * -1), Clip(planes.End, b, plan)];
        return new IfcSweptBody(section.Sweep(m, mid - axis * back, new Vec3(-u.Y, u.X, 0), axis, total, e.Bool("flipped")), clips, []);
    }

    /// <summary>
    /// A leaning column (decision 3782, S3): its type's section, square to the tilted axis, swept along it from a little under its
    /// lowest point to a little over its highest, clipped by its two ends' planes (level, square or attached under one plane each).
    /// Only when that is its body (nothing else cut it, no boolean end): the volume of what the views draw is the clipped sweep's.
    /// </summary>
    static IfcSweptBody? Leaning(IModelView m, IServices services, Entity e, ColumnTilt tilt)
    {
        var b = Columns.Built(m, e, services);
        if (b.Top.Boolean || b.Bottom.Boolean || b.Top.Planes.Count > 1 || b.Bottom.Planes.Count > 1) return null;
        var (outer, holes) = ColumnEnds.Rings(e, b.Section);
        var problems = new List<string>();
        if (ColumnEnds.Body(b, outer, holes, services, problems) is not { } plumb || Columns.Geometry(e, m, services) is not { Parts.Count: 1 } g) return null;
        var own = tilt.World(plumb);
        if (Math.Abs(Measure.Volume(own) - Measure.Volume(g.Parts[0].Solid)) > Math.Max(1e-9, Measure.Volume(own) * 1e-6)) return null;
        var axis = tilt.Axis;
        var origin = tilt.AxisAt(tilt.Z0);
        var along = own.Vertices.Select(v => Vec3.Dot(v - origin, axis)).ToList();
        var back = Math.Max(0, -along.Min()) + 1e-3;
        var total = along.Max() + back + 1e-3;
        IfcClip Clip(ColumnEnd x, bool top)
        {
            if (x.Planes.Count == 1) { var (p, n) = tilt.WorldPlane(x.Planes[0], top); return new IfcClip(p, n); }
            return new IfcClip(tilt.AxisAt(x.Axis), top ? Vec3.UnitZ : -Vec3.UnitZ);
        }
        // The section's x at rotation 0 is the plumb column's world x tilted with the axis (its turn about K, the axis it leans about).
        var r = e.Num("rotation") * Math.PI / 180;
        var xDir = Tilted(tilt, new Vec3(Math.Cos(r), Math.Sin(r), 0));
        return new IfcSweptBody(b.Section.Sweep(m, origin - axis * back, xDir, axis, total, false), [Clip(b.Top, true), Clip(b.Bottom, false)], []);
    }

    /// <summary>A vector of the plumb column turned with the axis (about the plan line square to the lean, by the lean): z goes to the axis.</summary>
    public static Vec3 Tilted(ColumnTilt t, Vec3 v) => t.Turn(v);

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
    public IReadOnlyList<Vec3>? AxisOf(IModelView m, Entity e) => e.Class == IfcClass.Beam && Beams.AxisInSpace(m, e) is var (a, b) ? [a, b]
        // A leaning column's axis (decision 3782, S3): from its base point to its top's on the tilted axis, as drawn.
        : e.Class == IfcClass.Column && ColumnLean.Of(m, e) is { } t ? [t.AxisAt(t.Z0), t.AxisAt(t.Z0 + Columns.Spec(m, e).Height)] : null;
}
