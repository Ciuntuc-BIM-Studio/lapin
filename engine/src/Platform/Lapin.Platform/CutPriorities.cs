using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Cut priorities applied to an element's parts: what cuts it (a column
/// through a wall, a slab over its head) is taken out of every part, by the
/// boolean library. Without the library the parts stay whole and say so.
/// </summary>
public static class CutPriorities
{
    /// <param name="shape">
    /// What the target makes of each element's envelope before it cuts (the element, its envelope): the solid to cut with, or null
    /// for none. A stair keeps the opening it made in the floor above (in-app report #227, decision 1125); null: every envelope as it is.
    /// </param>
    /// <param name="cut">
    /// When given (a placed part cut because it asked to be, decision 4335): the elements that did cut a part are added to it, and a
    /// cut must leave the part closed: one that would open it is tried again tool by tool, and kept whole, saying so, when it still would.
    /// </param>
    public static List<GeometryPart> Apply(Entity e, IModelView m, IServices? services, List<GeometryPart> parts, List<string> problems,
        Func<Entity, Solid, Solid?>? shape = null, List<Entity>? cut = null)
    {
        if (parts.Count == 0 || services?.Get<ICutters>() is not { } cutters) return parts;
        var bounds = parts.Select(p => Measure.Bounds(p.Solid)!.Value).ToList();
        var all = (new Vec3(bounds.Min(b => b.Min.X), bounds.Min(b => b.Min.Y), bounds.Min(b => b.Min.Z)), new Vec3(bounds.Max(b => b.Max.X), bounds.Max(b => b.Max.Y), bounds.Max(b => b.Max.Z)));
        // An opening is a void (in-app report #353): a cutter's envelope is its body without its openings (a wall's, a floor's), so
        // each one's openings that reach this element are taken out of it first, and a part standing in a wall's opening stays whole.
        shape = LessOpenings(m, services, all, shape);
        // By layers (decision 1036): each part by the other elements' layers ranked over its own material (else its element's rank).
        if (CutOrder.ByLayers(m)) return Said(ByLayers(e, m, services, cutters, parts, bounds, all, problems, shape, cut), parts, problems);
        var tools = cutters.ForEach(e, m, all).Select(x => (x.By, Solid: x.By == null ? x.Solid : shape(x.By, x.Solid))).Where(x => x.Solid != null).ToList();
        IReadOnlyList<Solid> by = [.. tools.Select(x => x.Solid!)];
        if (by.Count == 0) return parts;
        if (services.Get<ISolidBooleans>() is not { } booleans) { problems.Add("Cut priorities need the boolean library (manifold), missing here."); return parts; }
        // Each part by the cutters that reach it, not by all that reach the element: a roof's downpipes take its box down to the
        // ground, and a floor anywhere under it cut the covering it never meets (manifold returned it with edges shared by four faces).
        var boxes = by.Select(Measure.Bounds).ToList();
        var o = new List<GeometryPart>();
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var reach = Enumerable.Range(0, by.Count).Where(k => boxes[k] is { } b && Meets(b, bounds[i])).ToList();
            var mine = Touching([.. reach.Select(k => by[k])]);
            if (mine.Count == 0) { o.Add(part); continue; }
            // A cutter's faces lying on the part's (a column flush with a wall's face, both turned) moved out a hair, so no sliver is left (decision 519).
            try
            {
                if (Cut(booleans, part, mine, cut != null, reach.Select(k => tools[k].By), problems) is { } done)
                {
                    o.Add(done);
                    if (cut != null && !ReferenceEquals(done, part)) Took(cut, part.Solid, done.Solid, reach.Select(k => tools[k].By));
                }
            }
            catch (InvalidOperationException ex) { problems.Add($"{part.Name}: could not be cut ({ex.Message})."); o.Add(part); }
        }
        return Said(o, parts, problems);
    }

    /// <summary>
    /// A part less its cutters (made proud of its faces); null when nothing is left of it. With <paramref name="closed"/> (decision
    /// 4335) a cut that would leave it open is tried again one cutter at a time, and the part kept whole, saying so and naming the
    /// cutters, when it still would.
    /// </summary>
    static GeometryPart? Cut(ISolidBooleans booleans, GeometryPart part, List<Solid> mine, bool closed, IEnumerable<Entity?> by, List<string> problems)
    {
        if (booleans.Difference(part.Solid, mine.Select(t => Proud(t, part.Solid)).ToList(), part.Solid.Tag) is not { } cut) return null;
        // A placed part (closed: it asked to be cut) that lost nothing (a cutter's box meets its box, not its body: a bulb 2 cm off a
        // wall's face) is the part as it was, so it stays a copy of its shared body (decision 4497). Other elements keep manifold's
        // output, which closes what it was given (a stair's finish is cut again by its tests and exports).
        if (closed && Untouched(part.Solid, cut)) return part;
        if (!closed || cut.Faces.Length == 0 || Measure.OpenEdges(cut) == 0) return part with { Solid = cut, Pieces = CutPieces(part.Pieces, mine, booleans, Proud) };
        Solid? step = part.Solid;
        foreach (var t in mine)
        {
            if (step is not { Faces.Length: > 0 }) break;
            step = booleans.Difference(step, [Proud(t, step)], part.Solid.Tag);
        }
        if (step != null && (step.Faces.Length == 0 || Measure.OpenEdges(step) == 0)) return part with { Solid = step, Pieces = CutPieces(part.Pieces, mine, booleans, Proud) };
        var names = string.Join(", ", by.OfType<Entity>().Select(x => $"„{x.Name}”").Distinct());
        problems.Add($"{part.Name}: cut by {(names.Length > 0 ? names : "the elements ranked over it")} it would be left open, so it is kept whole.");
        return part;
    }

    /// <summary>Whether a cut left a solid as it was: its volume the same, to a part in a billion.</summary>
    internal static bool Untouched(Solid before, Solid after)
    {
        if (before.Faces.Length == 0 || after.Faces.Length == 0) return false;
        var (a, b) = (Measure.Volume(before), Measure.Volume(after));
        return Math.Abs(a - b) <= Math.Max(1e-12, 1e-9 * Math.Abs(a));
    }

    /// <summary>The cutters that took something from a part (its volume changed), added to <paramref name="cut"/> once each.</summary>
    static void Took(List<Entity> cut, Solid before, Solid after, IEnumerable<Entity?> by)
    {
        if (Math.Abs(Measure.Volume(before) - Measure.Volume(after)) <= 1e-9) return;
        foreach (var x in by) if (x != null && !cut.Any(c => c.Id == x.Id)) cut.Add(x);
    }

    /// <summary>The message an element cut away whole gives (in-app report #353: a part went without a word).</summary>
    public const string CutAwayWhole = "Nothing is left of it: the elements ranked over it in the cut order (Manage → Project settings… → Cut order) take it all. Raise its cut priority, or move it.";

    /// <summary>The parts as cut, the element saying so when the cut order took every one of them away.</summary>
    static List<GeometryPart> Said(List<GeometryPart> cut, List<GeometryPart> parts, List<string> problems)
    {
        if (parts.Any(p => p.Solid.Faces.Length > 0) && cut.All(p => p.Solid.Faces.Length == 0) && !problems.Contains(CutAwayWhole)) problems.Add(CutAwayWhole);
        return cut;
    }

    /// <summary>
    /// What a cutter's envelope cuts with: <paramref name="shape"/>'s (the target's own say, a stair's), less the cutter's openings
    /// (IfcRelVoidsElement, each its body by <see cref="IVoidShapes"/>) that reach <paramref name="bounds"/>; the envelope as it is when
    /// none reach them. Only the openings of the cutters near the element are read, and only theirs are worked out.
    /// </summary>
    static Func<Entity, Solid, Solid?> LessOpenings(IModelView m, IServices services, (Vec3 Min, Vec3 Max) bounds, Func<Entity, Solid, Solid?>? shape)
    {
        var shapes = services.All<IVoidShapes>();
        var booleans = services.Get<ISolidBooleans>();
        return (by, envelope) =>
        {
            var solid = shape == null ? envelope : shape(by, envelope);
            if (solid == null || shapes.Count == 0 || booleans == null || StoredBodies.Has(by)) return solid;
            List<Solid>? holes = null;
            foreach (var o in m.RelatedOf(by.Id, IfcClass.RelVoidsElement))
            {
                if (o.Class != IfcClass.OpeningElement) continue;
                Solid? hole = null;
                foreach (var vs in shapes) if ((hole = vs.Shape(o, m)) != null) break;
                if (hole != null && Measure.Bounds(hole) is { } hb && Meets(hb, bounds)) (holes ??= []).Add(hole);
            }
            if (holes == null) return solid;
            try { return booleans.Difference(solid, holes, solid.Tag) is { Faces.Length: > 0 } kept ? kept : null; }
            catch (InvalidOperationException) { return solid; }
        };
    }

    static List<GeometryPart> ByLayers(Entity e, IModelView m, IServices services, ICutters cutters, List<GeometryPart> parts, List<(Vec3 Min, Vec3 Max)> bounds,
        (Vec3 Min, Vec3 Max) all, List<string> problems, Func<Entity, Solid, Solid?>? shape, List<Entity>? cut)
    {
        IReadOnlyList<(Entity? By, Solid Solid, double Priority)> layers = shape == null && cut == null ? [.. cutters.ForLayers(e, m, all).Select(x => ((Entity?)null, x.Solid, x.Priority))]
            : [.. cutters.ForLayersEach(e, m, all).Select(x => (x.By, Solid: x.By == null || shape == null ? x.Solid : shape(x.By, x.Solid), x.Priority)).Where(x => x.Solid != null).Select(x => (x.By, x.Solid!, x.Priority))];
        if (layers.Count == 0) return parts;
        if (services.Get<ISolidBooleans>() is not { } booleans) { problems.Add("Cut priorities need the boolean library (manifold), missing here."); return parts; }
        var table = CutOrder.MaterialsOf(m);
        double own = cutters.PriorityOf(e, m) ?? 0;
        // Two materials ranked alike: the element's class decides, as in the cutters' list (ModuleCatalog.ForLayers).
        var tie = (cutters.ClassPriority(e.Class, m) ?? 0) / 1000.0;
        var boxes = layers.Select(l => Measure.Bounds(l.Solid)).ToList();
        var o = new List<GeometryPart>();
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var rank = (part.Material != null && Json.Number(table?[part.Material]) is { } p ? p : own) + tie;
            var reach = Enumerable.Range(0, layers.Count).Where(k => layers[k].Priority > rank && boxes[k] is { } b && Meets(b, bounds[i])).ToList();
            var mine = Touching([.. reach.Select(k => layers[k].Solid)]);
            if (mine.Count == 0) { o.Add(part); continue; }
            try
            {
                if (Cut(booleans, part, mine, cut != null, reach.Select(k => layers[k].By), problems) is { } done)
                {
                    o.Add(done);
                    if (cut != null && !ReferenceEquals(done, part)) Took(cut, part.Solid, done.Solid, reach.Select(k => layers[k].By));
                }
            }
            catch (InvalidOperationException ex) { problems.Add($"{part.Name}: could not be cut ({ex.Message})."); o.Add(part); }
        }
        return o;
    }

    /// <summary>
    /// The cutters of a part with those that touch each other face to face sunk a hair into each other (<see cref="Flush.Sunk"/>,
    /// 0.1 mm), the smaller face into the larger: two walls end to end (an apse's against the body's) only kiss in manifold, so
    /// what they cut out of a part that runs into both (a band 1 cm behind their faces) kept a fin of no thickness between them,
    /// welded back into edges shared by four faces (the Trei Ierarhi example's finding 5, decision 4216). Sunk, they share volume
    /// and the cut leaves none. What they take is the same: each grows only inside the other.
    /// </summary>
    internal static List<Solid> Touching(List<Solid> tools)
    {
        if (tools.Count < 2) return tools;
        var boxes = tools.Select(Measure.Bounds).ToList();
        static bool Touch((Vec3 Min, Vec3 Max)? a, (Vec3 Min, Vec3 Max)? b)
        {
            const double eps = 1e-6;
            return a is { } p && b is { } q && p.Min.X <= q.Max.X + eps && p.Max.X >= q.Min.X - eps && p.Min.Y <= q.Max.Y + eps && p.Max.Y >= q.Min.Y - eps
                && p.Min.Z <= q.Max.Z + eps && p.Max.Z >= q.Min.Z - eps;
        }
        var sunk = new List<Solid>(tools);
        for (var i = 1; i < tools.Count; i++)
            for (var j = 0; j < i; j++)
            {
                if (!Touch(boxes[i], boxes[j])) continue;
                var into = Flush.Sunk(sunk[i], tools[j]);
                if (!ReferenceEquals(into, sunk[i])) sunk[i] = into;
                else sunk[j] = Flush.Sunk(sunk[j], tools[i]);
            }
        return sunk;
    }

    /// <summary>A cutter made proud of a part's faces it lies on: a reference's body within its looser reach (decision 1008), any other to a micrometre.</summary>
    static Solid Proud(Solid tool, Solid part) => Flush.Proud(tool, part, tol: tool.Tag == StoredBodies.CutterTag ? StoredBodies.CutterFlush : Flush.On);

    /// <summary>
    /// A cut part's pieces (a roof covering's slopes, issue #139) cut by the tools that reach each (<paramref name="prepare"/>
    /// readies a tool for the piece), a piece cut away whole left out; null when one will not cut or fewer than two are left, so
    /// the part is written whole rather than in pieces that are not it.
    /// </summary>
    public static List<PartPiece>? CutPieces(IReadOnlyList<PartPiece>? pieces, IReadOnlyList<Solid> tools, ISolidBooleans booleans, Func<Solid, Solid, Solid>? prepare = null)
    {
        if (pieces == null) return null;
        var boxes = tools.Select(Measure.Bounds).ToList();
        var o = new List<PartPiece>();
        try
        {
            foreach (var pc in pieces)
            {
                if (Measure.Bounds(pc.Solid) is not { } b) continue;
                var mine = tools.Where((_, k) => boxes[k] is { } tb && Meets(tb, b)).Select(t => prepare?.Invoke(t, pc.Solid) ?? t).ToList();
                if (mine.Count == 0) { o.Add(pc); continue; }
                if (booleans.Difference(pc.Solid, mine, pc.Solid.Tag) is { } cut && cut.Faces.Length > 0) o.Add(pc with { Solid = cut });
            }
        }
        catch (InvalidOperationException) { return null; }
        return o.Count > 1 ? o : null;
    }

    /// <summary>Whether two boxes overlap by more than a touch, as <see cref="ICutters.For"/> reads it.</summary>
    static bool Meets((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b)
    {
        const double eps = 1e-6;
        return a.Min.X < b.Max.X - eps && a.Max.X > b.Min.X + eps && a.Min.Y < b.Max.Y - eps && a.Max.Y > b.Min.Y + eps && a.Min.Z < b.Max.Z - eps && a.Max.Z > b.Min.Z + eps;
    }
}
